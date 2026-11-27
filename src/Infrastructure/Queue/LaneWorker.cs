using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Videomatic.Infrastructure.Queue;

/// <summary>Runs one lane's Jobs, one at a time, with a pause between videos.</summary>
internal sealed partial class LaneWorker(
    Lane lane,
    JobClaims claims,
    JobRunner runner,
    WorkerOptions options,
    TimeProvider timeProvider,
    ILogger<LaneWorker> logger) : BackgroundService
{
    public const string UserName = "worker";

    private readonly Lane _lane = lane;
    private readonly JobClaims _claims = claims ?? throw new ArgumentNullException(nameof(claims));
    private readonly JobRunner _runner = runner ?? throw new ArgumentNullException(nameof(runner));
    private readonly WorkerOptions _options = options ?? throw new ArgumentNullException(nameof(options));
    private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    private readonly ILogger<LaneWorker> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var resumeAt = DateTimeOffset.MinValue;
        while (!stoppingToken.IsCancellationRequested)
        {
            // An exception escaping here would stop the whole app.
            try
            {
                var claimed = _timeProvider.GetUtcNow() < resumeAt
                    ? Result.NotFound()
                    : await _claims.Claim(_lane, stoppingToken);
                if (!claimed.IsSuccess)
                {
                    await Task.Delay(_options.JobCheck, _timeProvider, stoppingToken);
                }
                else
                {
                    // However the attempt ended, YouTube may have been asked.
                    await _runner.Run(claimed.Value, stoppingToken);
                    resumeAt = _timeProvider.GetUtcNow() + Pause();
                }
            }
            catch (Exception exception) when (exception.IsStoppingFor(stoppingToken))
            {
                return;
            }
            catch (Exception exception)
            {
                LogFailed(_logger, exception, _lane);
                await Task.Delay(_options.SaveRetry, _timeProvider, stoppingToken);
            }
        }
    }

    private TimeSpan Pause() => _options.PauseAtLeast
        + ((_options.PauseAtMost - _options.PauseAtLeast) * Random.Shared.NextDouble());

    [LoggerMessage(LogLevel.Error, "The worker of the {Lane} lane failed and carries on")]
    private static partial void LogFailed(ILogger logger, Exception exception, Lane lane);
}
