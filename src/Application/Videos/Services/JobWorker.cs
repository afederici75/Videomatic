using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Videomatic.Application.Videos.Specifications;

namespace Videomatic.Application.Videos.Services;

/// <summary>
/// Starts one kind of Job in the background, one at a time, and leaves the work to its runner. It claims
/// the next through its Video, keeps the claim while the runner works, and saves how the attempt went: a failure waits for another
/// attempt, a forbidden one gives up at once, and one cut short from outside or by a normal stop is handed
/// back unused. A Job left Running by a crash is claimed again once its claim runs out, or given up if that
/// was its last attempt. How an attempt went is saved again and again while the database is away.
/// </summary>
internal sealed class JobWorker<TRunner>(
    IServiceScopeFactory scopes, TimeProvider timeProvider, ILogger<JobWorker<TRunner>> logger)
    : BackgroundService
    where TRunner : class, IJobRunner
{
    private readonly IServiceScopeFactory _scopes = scopes ?? throw new ArgumentNullException(nameof(scopes));
    private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    private readonly ILogger<JobWorker<TRunner>> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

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
                _logger.LogWorkerInterrupted(TRunner.Kind, exception);
            }

            // After a Job the next may be waiting, so only what is left of the time between two is waited.
            var wait = ran ? TRunner.TimeBetweenStarts - _timeProvider.GetElapsedTime(started) : CheckInterval;
            if (wait > TimeSpan.Zero)
            {
                await Task.Delay(wait, _timeProvider, stoppingToken);
            }
        }
    }

    private static readonly string SpanName = $"{TRunner.Kind} Job";

    private const string VideoGone = "The Video is gone.";

    private const string StoppedDuringLastAttempt = "The app stopped during the last attempt.";

    // Picked, not measured.
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(1);

    // A third of the lease, so that two renewals can be missed before it runs out. Picked, not measured.
    private static readonly TimeSpan RenewalInterval = TimeSpan.FromSeconds(20);

    // Picked, not measured.
    private static readonly TimeSpan SaveRetryInterval = TimeSpan.FromSeconds(5);

    // Whether there was a Job to run.
    private async Task<bool> RunNextAsync(CancellationToken stoppingToken)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var videos = scope.ServiceProvider.GetRequiredService<IRepository<Video>>();
        if (await FindNextAsync(videos, stoppingToken) is not { } video)
        {
            return false;
        }

        var job = JobOf(video);
        // Under the span the Job was added in, so that an Import is one trace. Looking for it is in none.
        using var span = ApplicationTelemetry.Traces.StartActivity(
            SpanName, ActivityKind.Internal, job.TraceParent);
        if (job.State == JobState.Running && !job.HasAttemptsLeft)
        {
            await GiveUpAfterStopAsync(span, videos, video, job, stoppingToken);
            return true;
        }

        video.JobClaimed(TRunner.Kind, _timeProvider);
        // Before the claim is saved, so that the span says what it was for even if saving it fails.
        span.TagVideo(video);
        span.TagJob(job);
        // Saved before any work starts.
        await videos.UpdateAsync(video, stoppingToken);
        // Logged inside the new trace's span, so that the warning leads to it.
        if (job.TraceParent is null)
        {
            _logger.LogJobWithoutTrace(
                job.Id, video.Id, video.ProviderVideoId.Provider, video.ProviderVideoId.Value, job.Attempts);
        }

        await RunLoggedAttemptAsync(span, video, job, stoppingToken);
        return true;
    }

    // Null if no Job is to be run now. A Running one holds back the others of its kind until its claim runs out.
    private async Task<Video?> FindNextAsync(IRepository<Video> videos, CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        if (await videos.FirstOrDefaultAsync(
                new VideoWithRunningJobSpecification(TRunner.Kind), cancellationToken) is { } running)
        {
            return JobOf(running).LeaseUntil <= now ? running : null;
        }

        return await videos.FirstOrDefaultAsync(
            new NextVideoWaitingForJobSpecification(TRunner.Kind, now), cancellationToken);
    }

    private async Task GiveUpAfterStopAsync(
        Activity? span, IRepository<Video> videos, Video video, Job job, CancellationToken cancellationToken)
    {
        span.TagVideo(video);
        span.TagJob(job);
        span?.SetStatus(ActivityStatusCode.Error, StoppedDuringLastAttempt);
        video.JobGaveUp(TRunner.Kind, StoppedDuringLastAttempt, _timeProvider);
        _logger.LogGaveUpAfterStop(job.Id, video.Id, video.ProviderVideoId.Provider, video.ProviderVideoId.Value);
        await videos.UpdateAsync(video, cancellationToken);
    }

    private async Task RunLoggedAttemptAsync(
        Activity? span, Video video, Job job, CancellationToken stoppingToken)
    {
        var provider = video.ProviderVideoId.Provider;
        var providerVideoId = video.ProviderVideoId.Value;
        var attempt = job.Attempts;
        var started = _timeProvider.GetTimestamp();
        _logger.LogAttemptStarted(attempt, job.Id, video.Id, provider, providerVideoId);
        Result result;
        try
        {
            result = await AttemptWhileRenewingAsync(video.Id, stoppingToken);
        }
        catch (Exception exception) when (exception.IsStoppingFor(stoppingToken))
        {
            await HandBackAtStopAsync(video.Id);
            throw;
        }

        if (result.IsSuccessful())
        {
            _logger.LogAttemptFinished(attempt, job.Id, video.Id, provider, providerVideoId, Elapsed(started));
            return;
        }

        var reason = result.RefusalMessage();
        if (result.Status == ResultStatus.Unavailable)
        {
            _logger.LogAttemptHandedBack(attempt, job.Id, video.Id, provider, providerVideoId, reason);
            // Ctrl+C usually stops the app too, and then there is only the one try.
            if (stoppingToken.IsCancellationRequested)
            {
                await HandBackAtStopAsync(video.Id);
                return;
            }

            await SaveOutcomeAsync(video.Id, video => video.JobReleased(TRunner.Kind, null, _timeProvider), stoppingToken);
            return;
        }

        span?.SetStatus(ActivityStatusCode.Error, reason);
        var elapsed = Elapsed(started);
        var logged = false;
        await SaveOutcomeAsync(
            video.Id,
            video =>
            {
                RecordFailure(video, result.Status, reason);
                // Logged before it is saved, so that the reason is on record even if saving it fails, and once.
                if (!logged)
                {
                    LogFailure(video, reason, elapsed);
                    logged = true;
                }
            },
            stoppingToken);
    }

    private async Task<Result> AttemptWhileRenewingAsync(VideoId videoId, CancellationToken stoppingToken)
    {
        using var attempting = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        var renewing = RenewLeaseAsync(videoId, attempting.Token);
        try
        {
            return await AttemptAsync(videoId, stoppingToken);
        }
        finally
        {
            await attempting.CancelAsync();
            await renewing;
        }
    }

    // Makes one attempt. A crash is an error, as any other failure that may pass.
    private async Task<Result> AttemptAsync(VideoId videoId, CancellationToken cancellationToken)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var runner = scope.ServiceProvider.GetRequiredService<TRunner>();
        try
        {
            return await runner.RunAsync(videoId, cancellationToken);
        }
        catch (Exception exception) when (!exception.IsStoppingFor(cancellationToken))
        {
            // The span keeps the whole of it; the log line of the failure, only its message.
            Activity.Current.MarkFailed(exception);
            return Result.Error(exception.GetBaseException().Message);
        }
    }

    // Until the attempt ends. Each renewal is saved on its own, in no trace, and one that fails is only logged.
    private async Task RenewLeaseAsync(VideoId videoId, CancellationToken attemptToken)
    {
        Activity.Current = null;
        while (!attemptToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(RenewalInterval, _timeProvider, attemptToken);
                await using var scope = _scopes.CreateAsyncScope();
                var videos = scope.ServiceProvider.GetRequiredService<IRepository<Video>>();
                // The attempt may have ended, or the Video been Deleted, since the delay began.
                if (await videos.GetByIdAsync(videoId, attemptToken) is not { } video
                    || video.Jobs.SingleOrDefault(job => job.Kind == TRunner.Kind)?.State != JobState.Running)
                {
                    return;
                }

                video.JobLeaseRenewed(TRunner.Kind, _timeProvider);
                await videos.UpdateAsync(video, attemptToken);
            }
            catch (Exception exception) when (exception.IsStoppingFor(attemptToken))
            {
                return;
            }
            catch (Exception exception)
            {
                _logger.LogLeaseNotRenewed(TRunner.Kind, videoId, exception);
            }
        }
    }

    // Tried once, as the app is stopping. If it cannot be saved, the claim runs out as after a crash.
    private async Task HandBackAtStopAsync(VideoId videoId)
    {
        try
        {
            await SaveOutcomeOnceAsync(
                videoId, video => video.JobReleased(TRunner.Kind, null, _timeProvider), CancellationToken.None);
        }
        catch (DomainException exception)
        {
            _logger.LogOutcomeNotWanted(TRunner.Kind, videoId, exception.Message);
        }
        catch (Exception exception)
        {
            _logger.LogOutcomeToBeSavedAgain(TRunner.Kind, videoId, exception);
        }
    }

    // Tried until it is saved, the app stops, or the Video no longer allows it.
    private async Task SaveOutcomeAsync(VideoId videoId, Action<Video> change, CancellationToken stoppingToken)
    {
        while (true)
        {
            try
            {
                await SaveOutcomeOnceAsync(videoId, change, stoppingToken);
                return;
            }
            catch (DomainException exception)
            {
                _logger.LogOutcomeNotWanted(TRunner.Kind, videoId, exception.Message);
                return;
            }
            catch (Exception exception) when (!exception.IsStoppingFor(stoppingToken))
            {
                _logger.LogOutcomeToBeSavedAgain(TRunner.Kind, videoId, exception);
            }

            await Task.Delay(SaveRetryInterval, _timeProvider, stoppingToken);
        }
    }

    // In a scope of its own, so that nothing the attempt changed is saved with it.
    private async Task SaveOutcomeOnceAsync(VideoId videoId, Action<Video> change, CancellationToken cancellationToken)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var videos = scope.ServiceProvider.GetRequiredService<IRepository<Video>>();
        if (await videos.GetByIdAsync(videoId, cancellationToken) is not { } video)
        {
            _logger.LogOutcomeNotWanted(TRunner.Kind, videoId, VideoGone);
            return;
        }

        change(video);
        await videos.UpdateAsync(video, cancellationToken);
    }

    private void RecordFailure(Video video, ResultStatus status, string reason)
    {
        if (status == ResultStatus.Forbidden)
        {
            video.JobGaveUp(TRunner.Kind, reason, _timeProvider);
        }
        else
        {
            video.JobAttemptFailed(TRunner.Kind, reason, _timeProvider);
        }
    }

    private void LogFailure(Video video, string error, long elapsedMilliseconds)
    {
        var job = JobOf(video);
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

    private static Job JobOf(Video video) => video.Jobs.Single(job => job.Kind == TRunner.Kind);

    private long Elapsed(long started) => (long)_timeProvider.GetElapsedTime(started).TotalMilliseconds;
}

internal static partial class JobWorkerLogging
{
    [LoggerMessage(LogLevel.Error, "The worker of the {Kind} Jobs was interrupted and carries on")]
    public static partial void LogWorkerInterrupted(this ILogger logger, JobKind kind, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Job {JobId} of Video {VideoId} ({Provider} {ProviderVideoId}) has no saved trace, so attempt {Attempt} starts a new one")]
    public static partial void LogJobWithoutTrace(
        this ILogger logger, JobId jobId, VideoId videoId, Provider provider, string providerVideoId, int attempt);

    [LoggerMessage(LogLevel.Information, "Started attempt {Attempt} of Job {JobId} of Video {VideoId} ({Provider} {ProviderVideoId})")]
    public static partial void LogAttemptStarted(
        this ILogger logger, int attempt, JobId jobId, VideoId videoId, Provider provider, string providerVideoId);

    [LoggerMessage(LogLevel.Information, "Finished attempt {Attempt} of Job {JobId} of Video {VideoId} ({Provider} {ProviderVideoId}) in {ElapsedMilliseconds} ms")]
    public static partial void LogAttemptFinished(
        this ILogger logger, int attempt, JobId jobId, VideoId videoId, Provider provider, string providerVideoId, long elapsedMilliseconds);

    [LoggerMessage(LogLevel.Warning, "Attempt {Attempt} of Job {JobId} of Video {VideoId} ({Provider} {ProviderVideoId}) failed after {ElapsedMilliseconds} ms and will be tried again: {Error}")]
    public static partial void LogAttemptToBeTriedAgain(
        this ILogger logger, int attempt, JobId jobId, VideoId videoId, Provider provider, string providerVideoId, long elapsedMilliseconds, string error);

    [LoggerMessage(LogLevel.Error, "Attempt {Attempt} of Job {JobId} of Video {VideoId} ({Provider} {ProviderVideoId}) failed after {ElapsedMilliseconds} ms, and the Job gave up: {Error}")]
    public static partial void LogAttemptGaveUp(
        this ILogger logger, int attempt, JobId jobId, VideoId videoId, Provider provider, string providerVideoId, long elapsedMilliseconds, string error);

    [LoggerMessage(LogLevel.Information, "Attempt {Attempt} of Job {JobId} of Video {VideoId} ({Provider} {ProviderVideoId}) was handed back unused: {Reason}")]
    public static partial void LogAttemptHandedBack(
        this ILogger logger, int attempt, JobId jobId, VideoId videoId, Provider provider, string providerVideoId, string reason);

    [LoggerMessage(LogLevel.Error, "Job {JobId} of Video {VideoId} ({Provider} {ProviderVideoId}) gave up, as the app stopped during its last attempt")]
    public static partial void LogGaveUpAfterStop(
        this ILogger logger, JobId jobId, VideoId videoId, Provider provider, string providerVideoId);

    [LoggerMessage(LogLevel.Warning, "How the attempt at the {Kind} Job of Video {VideoId} went could not be saved, and will be saved again")]
    public static partial void LogOutcomeToBeSavedAgain(this ILogger logger, JobKind kind, VideoId videoId, Exception exception);

    [LoggerMessage(LogLevel.Information, "How the attempt at the {Kind} Job of Video {VideoId} went was not saved, as the Video changed meanwhile: {Reason}")]
    public static partial void LogOutcomeNotWanted(this ILogger logger, JobKind kind, VideoId videoId, string reason);

    [LoggerMessage(LogLevel.Warning, "The claim on the {Kind} Job of Video {VideoId} could not be renewed")]
    public static partial void LogLeaseNotRenewed(this ILogger logger, JobKind kind, VideoId videoId, Exception exception);
}
