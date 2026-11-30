using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Videomatic.Application.Videos.Commands;
using Videomatic.Application.Videos.Specifications;
using ISender = Videomatic.SharedKernel.CQRS.ISender;

namespace Videomatic.Application.Videos;

/// <summary>
/// Runs the details Jobs in the background, one at a time: claims the next through its Video, sends its
/// command, and records on the Job an attempt that failed.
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
            // An exception that escaped would stop the whole app.
            try
            {
                ran = await RunNextAsync(stoppingToken);
            }
            catch (Exception exception) when (!exception.IsStoppingFor(stoppingToken))
            {
                _logger.LogWorkerInterrupted(exception);
            }

            // After a Job the next may be waiting, so it is looked for at once.
            if (!ran)
            {
                await Task.Delay(CheckInterval, _timeProvider, stoppingToken);
            }
        }
    }

    // Picked, not measured.
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(1);

    // Whether there was a Job to run.
    private async Task<bool> RunNextAsync(CancellationToken cancellationToken)
    {
        if (await ClaimNextAsync(cancellationToken) is not { } videoId)
        {
            return false;
        }

        if (await AttemptAsync(videoId, cancellationToken) is { } error)
        {
            await RecordFailureAsync(videoId, error, cancellationToken);
        }

        return true;
    }

    // Saved before any work starts. Null if no Job is to be run now.
    private async Task<VideoId?> ClaimNextAsync(CancellationToken cancellationToken)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var videos = scope.ServiceProvider.GetRequiredService<IRepository<Video>>();
        var specification = new NextVideoNeedingDetailsSpecification(_timeProvider.GetUtcNow());
        var video = await videos.FirstOrDefaultAsync(specification, cancellationToken);
        if (video is null)
        {
            return null;
        }

        video.JobClaimed(JobKind.Details, _timeProvider);
        await videos.UpdateAsync(video, cancellationToken);
        return video.Id;
    }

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
    private async Task RecordFailureAsync(VideoId videoId, string error, CancellationToken cancellationToken)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var videos = scope.ServiceProvider.GetRequiredService<IRepository<Video>>();
        var video = await videos.GetByIdAsync(videoId, cancellationToken)
            ?? throw new InvalidOperationException($"Video {videoId} was claimed and cannot be found.");
        video.JobAttemptFailed(JobKind.Details, error, _timeProvider);
        await videos.UpdateAsync(video, cancellationToken);
    }
}
