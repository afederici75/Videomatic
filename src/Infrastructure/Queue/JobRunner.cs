using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Videomatic.Application.Jobs;
using Videomatic.Infrastructure.Persistence;
using Videomatic.SharedKernel.UserContext;

namespace Videomatic.Infrastructure.Queue;

/// <summary>
/// Makes one attempt at a claimed Job: sends its command, then saves how it went. What the command
/// changed is saved with the Job, in one transaction, and the saving is retried for as long as the
/// database is away, so that no finished work is done again.
/// </summary>
internal sealed partial class JobRunner(
    IServiceScopeFactory scopes,
    LeaseRenewal renewal,
    WorkerOptions options,
    TimeProvider timeProvider,
    ILogger<JobRunner> logger)
{
    private readonly IServiceScopeFactory _scopes = scopes ?? throw new ArgumentNullException(nameof(scopes));
    private readonly LeaseRenewal _renewal = renewal ?? throw new ArgumentNullException(nameof(renewal));
    private readonly WorkerOptions _options = options ?? throw new ArgumentNullException(nameof(options));
    private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    private readonly ILogger<JobRunner> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    private DateTime Now => _timeProvider.GetUtcNow().UtcDateTime;

    /// <returns>Whether the work was attempted, rather than handed back.</returns>
    public async Task<bool> Run(ClaimedJob claimed, CancellationToken stopping)
    {
        using var span = JobTraces.Start(
            claimed.Command, claimed.TraceParent, claimed.JobId, claimed.VideoId, claimed.Attempt);
        LogStarted(_logger, claimed.Command, claimed.JobId.Value, claimed.VideoId.Value, claimed.Attempt);
        using var lost = new CancellationTokenSource();
        using var work = CancellationTokenSource.CreateLinkedTokenSource(stopping, lost.Token);
        using var done = new CancellationTokenSource();
        var renewing = _renewal.Run(claimed, lost, done.Token);
        // A shutdown gives finished work a little longer to be saved, and then gives up on it.
        using var saving = CancellationTokenSource.CreateLinkedTokenSource(lost.Token);
        using var grace = stopping.Register(() => saving.CancelAfter(_options.SaveGrace));
        try
        {
            await using var scope = CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<VideomaticDbContext>();
            var job = await database.Jobs.SingleAsync(
                x => x.Id == claimed.JobId && x.LeaseToken == claimed.LeaseToken, work.Token);
            var result = await scope.ServiceProvider.GetRequiredService<ISender>()
                .Send(JobCommands.Read(job), work.Token);
            if (result.IsSuccessful())
            {
                job.Succeed(Now);
                await Save(database, claimed, saving.Token);
                LogSucceeded(_logger, claimed.Command, claimed.JobId.Value, claimed.VideoId.Value, claimed.Attempt);
                return true;
            }

            var reason = result.RefusalMessage();
            span?.SetStatus(ActivityStatusCode.Error, reason);
            if (result.Status == ResultStatus.Unavailable)
            {
                await Record(claimed, x => x.Release(Now + _options.VaultWait, reason), saving.Token);
                return false;
            }

            // A refusal that asking again cannot change ends the Job at once.
            await Record(
                claimed,
                x =>
                {
                    if (result.Status == ResultStatus.Invalid)
                    {
                        x.GiveUp(reason, Now);
                    }
                    else
                    {
                        x.FailAttempt(reason, Now);
                    }
                },
                saving.Token);
            return true;
        }
        catch (Exception) when (stopping.IsCancellationRequested && !lost.IsCancellationRequested
            && !saving.IsCancellationRequested)
        {
            // A normal shutdown uses no attempt.
            await Record(claimed, x => x.Release(Now), saving.Token);
            return false;
        }
        catch (Exception exception) when (lost.IsCancellationRequested || exception is DbUpdateConcurrencyException)
        {
            LogDropped(_logger, claimed.JobId.Value);
            return true;
        }
        catch (Exception exception) when (!saving.IsCancellationRequested)
        {
            span.MarkFailed(exception);
            await Record(claimed, x => x.FailAttempt(exception.Message, Now), saving.Token);
            return true;
        }
        finally
        {
            await done.CancelAsync();
            await renewing;
        }
    }

    // In a scope of its own, so that nothing a failed attempt changed is saved.
    private async Task Record(ClaimedJob claimed, Action<Job> change, CancellationToken cancellationToken)
    {
        await using var scope = CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<VideomaticDbContext>();
        var job = await Patiently(
            () => database.Jobs.SingleOrDefaultAsync(
                x => x.Id == claimed.JobId && x.LeaseToken == claimed.LeaseToken, cancellationToken),
            claimed,
            cancellationToken);
        if (job is null)
        {
            LogDropped(_logger, claimed.JobId.Value);
            return;
        }

        change(job);
        await Save(database, claimed, cancellationToken);
        switch (job.State)
        {
            case JobState.Failed:
                LogGaveUp(_logger, claimed.JobId.Value, claimed.VideoId.Value, claimed.Attempt, job.LastError);
                break;
            case JobState.Waiting when job.Attempts == claimed.Attempt:
                LogWillRetry(_logger, claimed.JobId.Value, claimed.VideoId.Value, claimed.Attempt, job.LastError);
                break;
            default:
                LogReleased(_logger, claimed.JobId.Value, claimed.VideoId.Value);
                break;
        }
    }

    private AsyncServiceScope CreateScope()
    {
        var scope = _scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<BackgroundUser>().ActAs(LaneWorker.UserName);
        return scope;
    }

    private Task<int> Save(VideomaticDbContext database, ClaimedJob claimed, CancellationToken cancellationToken) =>
        Patiently(() => database.SaveChangesAsync(cancellationToken), claimed, cancellationToken);

    private async Task<T> Patiently<T>(Func<Task<T>> action, ClaimedJob claimed, CancellationToken cancellationToken)
    {
        while (true)
        {
            try
            {
                return await action();
            }
            catch (Exception exception) when (exception is not DbUpdateConcurrencyException
                && !cancellationToken.IsCancellationRequested)
            {
                LogCannotSave(_logger, exception, claimed.JobId.Value);
                await Task.Delay(_options.SaveRetry, _timeProvider, cancellationToken);
            }
        }
    }

    [LoggerMessage(LogLevel.Information, "Started {Command} as Job {JobId} of Video {VideoId}, attempt {Attempt}")]
    private static partial void LogStarted(ILogger logger, string command, int jobId, int videoId, int attempt);

    [LoggerMessage(LogLevel.Information, "Finished {Command} as Job {JobId} of Video {VideoId}, attempt {Attempt}")]
    private static partial void LogSucceeded(ILogger logger, string command, int jobId, int videoId, int attempt);

    [LoggerMessage(LogLevel.Warning, "Job {JobId} of Video {VideoId} failed attempt {Attempt} and will retry: {Reason}")]
    private static partial void LogWillRetry(ILogger logger, int jobId, int videoId, int attempt, string? reason);

    [LoggerMessage(LogLevel.Error, "Job {JobId} of Video {VideoId} gave up on attempt {Attempt}: {Reason}")]
    private static partial void LogGaveUp(ILogger logger, int jobId, int videoId, int attempt, string? reason);

    [LoggerMessage(LogLevel.Information, "Job {JobId} of Video {VideoId} was handed back, using no attempt")]
    private static partial void LogReleased(ILogger logger, int jobId, int videoId);

    [LoggerMessage(LogLevel.Warning, "Job {JobId} is no longer held by this worker, so nothing was saved")]
    private static partial void LogDropped(ILogger logger, int jobId);

    [LoggerMessage(LogLevel.Warning, "How Job {JobId} went cannot be saved yet")]
    private static partial void LogCannotSave(ILogger logger, Exception exception, int jobId);
}
