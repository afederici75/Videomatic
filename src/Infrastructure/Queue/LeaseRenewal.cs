using Microsoft.Extensions.Logging;
using OpenTelemetry;
using Videomatic.Infrastructure.Persistence;

namespace Videomatic.Infrastructure.Queue;

/// <summary>Keeps a worker's claim alive while its Job runs, and notices when the claim is gone.</summary>
internal sealed partial class LeaseRenewal(
    IServiceScopeFactory scopes,
    WorkerOptions options,
    TimeProvider timeProvider,
    ILogger<LeaseRenewal> logger)
{
    // Often enough that one missed renewal, or two, loses nothing.
    private const int RenewalsPerLease = 4;

    private readonly IServiceScopeFactory _scopes = scopes ?? throw new ArgumentNullException(nameof(scopes));
    private readonly WorkerOptions _options = options ?? throw new ArgumentNullException(nameof(options));
    private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    private readonly ILogger<LeaseRenewal> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    /// <summary>Renews until cancelled.</summary>
    /// <param name="lost">Cancelled when the claim is no longer this worker's.</param>
    public async Task Run(ClaimedJob claimed, CancellationTokenSource lost, CancellationToken cancellationToken)
    {
        using var quiet = SuppressInstrumentationScope.Begin();
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(_options.Lease / RenewalsPerLease, _timeProvider, cancellationToken);
                await using var scope = _scopes.CreateAsyncScope();
                var database = scope.ServiceProvider.GetRequiredService<VideomaticDbContext>();
                DateTime? until = _timeProvider.GetUtcNow().UtcDateTime + _options.Lease;
                var renewed = await database.Jobs
                    .Where(job => job.Id == claimed.JobId && job.LeaseToken == claimed.LeaseToken)
                    .ExecuteUpdateAsync(
                        job => job.SetProperty(x => x.LeaseUntil, until), cancellationToken);
                if (renewed == 0 && !cancellationToken.IsCancellationRequested)
                {
                    LogLost(_logger, claimed.JobId.Value);
                    await lost.CancelAsync();
                    return;
                }
            }
            catch (Exception exception) when (exception.IsStoppingFor(cancellationToken))
            {
                return;
            }
            catch (Exception exception)
            {
                LogNotRenewed(_logger, exception, claimed.JobId.Value);
            }
        }
    }

    [LoggerMessage(LogLevel.Warning, "Job {JobId} is no longer held by this worker")]
    private static partial void LogLost(ILogger logger, int jobId);

    [LoggerMessage(LogLevel.Warning, "The lease of Job {JobId} could not be renewed")]
    private static partial void LogNotRenewed(ILogger logger, Exception exception, int jobId);
}
