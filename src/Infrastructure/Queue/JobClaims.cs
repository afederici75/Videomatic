using System.Diagnostics;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using Videomatic.Application;
using Videomatic.Infrastructure.Persistence;
using Videomatic.Infrastructure.Persistence.Configurations;
using Videomatic.SharedKernel.UserContext;

namespace Videomatic.Infrastructure.Queue;

/// <summary>
/// Takes the next Job of a lane. Looking leaves no trace, as it happens every second.
/// </summary>
internal sealed partial class JobClaims(
    IServiceScopeFactory scopes,
    IVault vault,
    WorkerOptions options,
    TimeProvider timeProvider,
    ILogger<JobClaims> logger)
{
    private readonly IServiceScopeFactory _scopes = scopes ?? throw new ArgumentNullException(nameof(scopes));
    private readonly IVault _vault = vault ?? throw new ArgumentNullException(nameof(vault));
    private readonly WorkerOptions _options = options ?? throw new ArgumentNullException(nameof(options));
    private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    private readonly ILogger<JobClaims> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <returns>The Job taken, or not found when there is none to take now.</returns>
    public async Task<Result<ClaimedJob>> Claim(Lane lane, CancellationToken cancellationToken)
    {
        await using var scope = _scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<BackgroundUser>().ActAs(LaneWorker.UserName);
        var database = scope.ServiceProvider.GetRequiredService<VideomaticDbContext>();
        var now = _timeProvider.GetUtcNow().UtcDateTime;

        Job? job;
        using (SuppressInstrumentationScope.Begin())
        {
            var running = await database.Jobs.FirstOrDefaultAsync(
                candidate => candidate.Lane == lane && candidate.State == JobState.Running, cancellationToken);
            if (running is not null && !running.HasExpiredLease(now))
            {
                return Result.NotFound();
            }

            job = running ?? await database.Jobs
                .Where(candidate => candidate.Lane == lane
                    && candidate.State == JobState.Waiting
                    && candidate.NotBefore <= now)
                .OrderBy(candidate => candidate.Id)
                .FirstOrDefaultAsync(cancellationToken);
        }

        if (job is null)
        {
            return Result.NotFound();
        }

        var traceParent = database.Entry(job).Property<string?>(JobConfiguration.TraceParent).CurrentValue;
        if (job.HasExpiredLease(now) && job.Attempts >= Job.MaxAttempts)
        {
            await Abandon(database, job, traceParent, now, cancellationToken);
            return Result.NotFound();
        }

        using (SuppressInstrumentationScope.Begin())
        {
            // A Job claimed now could only wait for the Vault, so it is left where it is.
            if (!VaultIsReady())
            {
                return Result.NotFound();
            }

            var waited = job.State == JobState.Waiting ? now - job.NotBefore : (TimeSpan?)null;
            job.Claim(now, _options.Lease);
            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception)
            {
                // Someone else was quicker.
                LogNotClaimed(_logger, exception, job.Id.Value);
                return Result.NotFound();
            }

            if (waited is { } wait)
            {
                ApplicationTelemetry.JobWait.Record(
                    wait.TotalSeconds, new KeyValuePair<string, object?>(nameof(Job.Lane), lane.ToString()));
            }
        }

        return new ClaimedJob(job.Id, job.LeaseToken!.Value, job.VideoId, job.Command, job.Attempts, traceParent);
    }

    private bool VaultIsReady() => _vault.Check().IsSuccessful() && _vault.HasVaultFolder() && _vault.HasNotesFolder();

    private async Task Abandon(
        VideomaticDbContext database, Job job, string? traceParent, DateTime now, CancellationToken cancellationToken)
    {
        using var span = JobTraces.Start(job.Command, traceParent, job.Id, job.VideoId, job.Attempts);
        job.Abandon(now);
        await database.SaveChangesAsync(cancellationToken);
        span?.SetStatus(ActivityStatusCode.Error, job.LastError);
        LogAbandoned(_logger, job.Id.Value, job.VideoId.Value, job.Attempts);
    }

    [LoggerMessage(LogLevel.Debug, "Job {JobId} was not claimed")]
    private static partial void LogNotClaimed(ILogger logger, Exception exception, int jobId);

    [LoggerMessage(LogLevel.Error, "Job {JobId} of Video {VideoId} gave up: attempt {Attempt} never finished")]
    private static partial void LogAbandoned(ILogger logger, int jobId, int videoId, int attempt);
}
