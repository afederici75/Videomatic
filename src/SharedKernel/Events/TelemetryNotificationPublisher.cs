using Videomatic.SharedKernel.Behaviors;
using Videomatic.SharedKernel.Behaviors.Tracing;

namespace Videomatic.SharedKernel.Events;

/// <summary>
/// Runs an event's handlers one after another, each logged and with a span of its own, so that no handler
/// does either. The pipeline behaviors do not run around event handlers.
/// </summary>
public sealed class TelemetryNotificationPublisher(
    TracingBehaviorOptions options, TimeProvider timeProvider, ILogger<TelemetryNotificationPublisher> logger)
    : INotificationPublisher
{
    private readonly TracingBehaviorOptions _options = options ?? throw new ArgumentNullException(nameof(options));
    private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    private readonly ILogger<TelemetryNotificationPublisher> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public async Task Publish(
        IEnumerable<NotificationHandlerExecutor> handlerExecutors,
        INotification notification,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(handlerExecutors);
        ArgumentNullException.ThrowIfNull(notification);
        foreach (var executor in handlerExecutors)
        {
            await RunAsync(executor, notification, cancellationToken);
        }
    }

    private async Task RunAsync(
        NotificationHandlerExecutor executor, INotification notification, CancellationToken cancellationToken)
    {
        var handlerName = executor.HandlerInstance.GetType().Name;
        var ids = MessageIds.Of(notification);
        var described = ids.Described();
        using var span = _options.Source.StartActivity(handlerName);
        span.SetTags(ids);

        using var about = _logger.BeginScope(
            ids.Append(new KeyValuePair<string, object>("EventName", notification.GetType().Name)).ToList());
        _logger.LogHandlerStarted(handlerName, described);
        var started = _timeProvider.GetTimestamp();
        try
        {
            await executor.HandlerCallback(notification, cancellationToken);
            _logger.LogHandlerFinished(handlerName, Elapsed(started), described);
        }
        catch (Exception exception) when (exception.IsStoppingFor(cancellationToken))
        {
            _logger.LogHandlerCancelled(handlerName, Elapsed(started), described);
            throw;
        }
        catch (Exception exception)
        {
            span.MarkFailed(exception);
            // The publisher of the event logs the exception, as only it knows whether it will try again.
            _logger.LogHandlerFailed(handlerName, Elapsed(started), described);
            throw;
        }
    }

    private long Elapsed(long started) => (long)_timeProvider.GetElapsedTime(started).TotalMilliseconds;
}
