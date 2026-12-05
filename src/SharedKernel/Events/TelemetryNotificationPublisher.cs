using Videomatic.SharedKernel.Behaviors.Tracing;

namespace Videomatic.SharedKernel.Events;

/// <summary>
/// Runs an event's handlers one after another, each with a span of its own, so that no handler starts one.
/// Which IDs it is about, the handler adds. The pipeline behaviors do not run around event handlers.
/// </summary>
public sealed class TelemetryNotificationPublisher(TracingBehaviorOptions options) : INotificationPublisher
{
    private readonly TracingBehaviorOptions _options = options ?? throw new ArgumentNullException(nameof(options));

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
        using var span = _options.Source.StartActivity(executor.HandlerInstance.GetType().Name);
        try
        {
            await executor.HandlerCallback(notification, cancellationToken);
        }
        catch (Exception exception) when (!exception.IsStoppingFor(cancellationToken))
        {
            // The publisher of the event logs the exception, as only it knows whether it will try again.
            span.MarkFailed(exception);
            throw;
        }
    }
}
