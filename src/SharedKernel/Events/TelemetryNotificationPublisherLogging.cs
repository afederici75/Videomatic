namespace Videomatic.SharedKernel.Events;

internal static partial class TelemetryNotificationPublisherLogging
{
    [LoggerMessage(LogLevel.Information, "Started {HandlerName} for {EventName}")]
    public static partial void LogHandlerStarted(this ILogger logger, string handlerName, string eventName);

    [LoggerMessage(LogLevel.Information, "Finished {HandlerName} for {EventName}")]
    public static partial void LogHandlerFinished(this ILogger logger, string handlerName, string eventName);

    [LoggerMessage(LogLevel.Information, "Cancelled {HandlerName} for {EventName}")]
    public static partial void LogHandlerCancelled(this ILogger logger, string handlerName, string eventName);

    [LoggerMessage(LogLevel.Warning, "Failed in {HandlerName} for {EventName}")]
    public static partial void LogHandlerFailed(this ILogger logger, string handlerName, string eventName);
}
