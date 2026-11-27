using Videomatic.SharedKernel.Behaviors.Tracing;
using Videomatic.SharedKernel.Events;

namespace Videomatic.SharedKernel.Behaviors.Logging;

/// <summary>
/// Runs each handler of an event inside a span and log lines of its own, which the command behaviors
/// cannot do for events, so that no handler traces or logs.
/// </summary>
public sealed class EventTelemetryPublisher(ILogger<EventTelemetryPublisher> logger, TracingBehaviorOptions options)
    : INotificationPublisher
{
    private readonly ILogger<EventTelemetryPublisher> _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    private readonly TracingBehaviorOptions _options = options ?? throw new ArgumentNullException(nameof(options));

    public async Task Publish(
        IEnumerable<NotificationHandlerExecutor> handlerExecutors,
        INotification notification,
        CancellationToken cancellationToken)
    {
        var ids = StronglyTypedIds.Of(notification);
        foreach (var executor in handlerExecutors)
        {
            var name = executor.HandlerInstance.GetType().Name;
            using var span = _options.Source.StartActivity(name);
            foreach (var (key, value) in ids)
            {
                span?.SetTag(key, value);
            }

            using var scope = _logger.BeginScope(ids);
            _logger.LogStarted(LogLevel.Information, name);
            try
            {
                await executor.HandlerCallback(notification, cancellationToken);
                _logger.LogFinished(LogLevel.Information, name, ResultStatus.Ok);
            }
            catch (Exception exception) when (exception.IsStoppingFor(cancellationToken))
            {
                _logger.LogCancelled(LogLevel.Information, name);
                throw;
            }
            catch (EventPostponedException postponed)
            {
                span?.SetStatus(ActivityStatusCode.Error, postponed.Outcome.ToString());
                _logger.LogPostponed(name, postponed.Outcome, postponed.Message);
                throw;
            }
            catch (Exception exception)
            {
                span.MarkFailed(exception);
                _logger.LogCrashed(exception, name);
                throw;
            }
        }
    }
}
