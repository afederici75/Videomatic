using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Videomatic.Application.Videos.Commands;
using Videomatic.Application.Videos.Specifications;
using Videomatic.SharedKernel.Behaviors;
using ISender = Videomatic.SharedKernel.CQRS.ISender;

namespace Videomatic.Application.Videos;

/// <summary>
/// Runs the details Jobs in the background, one at a time: claims the next through its Video, sends its
/// command, and records on the Job an attempt that failed. Each starts a while after the one before it
/// started, so that the Provider is not asked too often.
/// </summary>
internal sealed class DetailsJobWorker(
    IServiceScopeFactory scopes, TimeProvider timeProvider, ILogger<DetailsJobWorker> logger)
    : BackgroundService
{
    private readonly IServiceScopeFactory _scopes = scopes ?? throw new ArgumentNullException(nameof(scopes));
    private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    private readonly ILogger<DetailsJobWorker> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var ran = false;
            var started = _timeProvider.GetTimestamp();
            // An exception that escaped would stop the whole app.
            try
            {
                ran = await RunNextAsync(stoppingToken);
            }
            catch (Exception exception) when (!exception.IsStoppingFor(stoppingToken))
            {
                _logger.LogWorkerInterrupted(exception);
            }

            // After a Job the next may be waiting, so only what is left of the time between two is waited.
            var wait = ran ? TimeBetweenStarts - _timeProvider.GetElapsedTime(started) : CheckInterval;
            if (wait > TimeSpan.Zero)
            {
                await Task.Delay(wait, _timeProvider, stoppingToken);
            }
        }
    }

    private const string SpanName = "Details Job";
    private const string AttemptName = "Attempt";

    // Picked, not measured.
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(1);

    // Picked: downloads 5 to 10 s apart were tested and not refused, and nothing shorter was tried.
    private static readonly TimeSpan TimeBetweenStarts = TimeSpan.FromSeconds(5);

    // Whether there was a Job to run.
    private async Task<bool> RunNextAsync(CancellationToken cancellationToken)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var videos = scope.ServiceProvider.GetRequiredService<IRepository<Video>>();
        if (await FindNextAsync(videos, cancellationToken) is not { } video)
        {
            return false;
        }

        var job = DetailsJob(video);
        // Under the span the Job was added in, so that an Import is one trace. Looking for it is in none.
        using var span = ApplicationTelemetry.Traces.StartActivity(
            SpanName, ActivityKind.Internal, job.TraceParent);
        video.JobClaimed(JobKind.Details, _timeProvider);
        // Before the claim is saved, so that the span says what it was for even if saving it fails.
        var carried = Carried(video, job);
        span.SetTags(carried);
        // So that every line logged during the attempt says which it is.
        using var about = _logger.BeginScope(carried);
        // Saved before any work starts.
        await videos.UpdateAsync(video, cancellationToken);
        // Logged inside the new trace's span, so that the warning leads to it.
        if (job.TraceParent is null)
        {
            _logger.LogJobWithoutTrace(
                job.Id, video.Id, video.ProviderVideoId.Provider, video.ProviderVideoId.Value, job.Attempts);
        }

        await RunLoggedAttemptAsync(span, video, job, cancellationToken);
        return true;
    }

    private async Task RunLoggedAttemptAsync(
        Activity? span, Video video, Job job, CancellationToken cancellationToken)
    {
        var provider = video.ProviderVideoId.Provider;
        var providerVideoId = video.ProviderVideoId.Value;
        var started = _timeProvider.GetTimestamp();
        _logger.LogAttemptStarted(job.Attempts, job.Id, video.Id, provider, providerVideoId);
        if (await AttemptAsync(video.Id, cancellationToken) is not { } error)
        {
            _logger.LogAttemptFinished(job.Attempts, job.Id, video.Id, provider, providerVideoId, Elapsed(started));
            return;
        }

        span?.SetStatus(ActivityStatusCode.Error, error);
        await RecordFailureAsync(video.Id, error, Elapsed(started), cancellationToken);
    }

    // Null if no Job is to be run now.
    private async Task<Video?> FindNextAsync(IRepository<Video> videos, CancellationToken cancellationToken)
    {
        var specification = new NextVideoNeedingDetailsSpecification(_timeProvider.GetUtcNow());
        return await videos.FirstOrDefaultAsync(specification, cancellationToken);
    }

    private static Job DetailsJob(Video video) => video.Jobs.Single(job => job.Kind == JobKind.Details);

    // What the attempt's span says it was about: the IDs, named as everywhere else, and which attempt it is.
    private static IReadOnlyList<KeyValuePair<string, object>> Carried(Video video, Job job) =>
    [
        .. MessageIds.Of(new { VideoId = video.Id, video.ProviderVideoId, JobId = job.Id }),
        new(AttemptName, job.Attempts),
    ];

    // Makes one attempt. Why it failed, or null if it did not.
    private async Task<string?> AttemptAsync(VideoId videoId, CancellationToken cancellationToken)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var sender = scope.ServiceProvider.GetRequiredService<ISender>();
        try
        {
            var result = await sender.Send(new FetchDetailsCommand(videoId), cancellationToken);
            return result.IsSuccessful() ? null : result.RefusalMessage();
        }
        catch (Exception exception) when (!exception.IsStoppingFor(cancellationToken))
        {
            // The command's own log line holds the whole of it.
            return exception.GetBaseException().Message;
        }
    }

    // In a scope of its own, so that nothing the failed attempt changed is saved.
    private async Task RecordFailureAsync(
        VideoId videoId, string error, long elapsedMilliseconds, CancellationToken cancellationToken)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var videos = scope.ServiceProvider.GetRequiredService<IRepository<Video>>();
        var video = await videos.GetByIdAsync(videoId, cancellationToken)
            ?? throw new InvalidOperationException($"Video {videoId} was claimed and cannot be found.");
        video.JobAttemptFailed(JobKind.Details, error, _timeProvider);
        LogFailure(video, error, elapsedMilliseconds);
        await videos.UpdateAsync(video, cancellationToken);
    }

    // Logged before it is saved, so that the reason is on record even if saving it fails.
    private void LogFailure(Video video, string error, long elapsedMilliseconds)
    {
        var job = DetailsJob(video);
        var provider = video.ProviderVideoId.Provider;
        var providerVideoId = video.ProviderVideoId.Value;
        if (job.State == JobState.Failed)
        {
            _logger.LogAttemptGaveUp(
                job.Attempts, job.Id, video.Id, provider, providerVideoId, elapsedMilliseconds, error);
        }
        else
        {
            _logger.LogAttemptToBeTriedAgain(
                job.Attempts, job.Id, video.Id, provider, providerVideoId, elapsedMilliseconds, error);
        }
    }

    private long Elapsed(long started) => (long)_timeProvider.GetElapsedTime(started).TotalMilliseconds;
}
