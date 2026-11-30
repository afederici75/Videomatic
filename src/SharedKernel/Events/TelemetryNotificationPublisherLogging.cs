namespace Videomatic.SharedKernel.Events;

internal static partial class TelemetryNotificationPublisherLogging
{
    [LoggerMessage(LogLevel.Information, "Started {HandlerName}{Ids}")]
    public static partial void LogHandlerStarted(this ILogger logger, string handlerName, string ids);

    [LoggerMessage(LogLevel.Information, "Finished {HandlerName} in {ElapsedMilliseconds} ms{Ids}")]
    public static partial void LogHandlerFinished(
        this ILogger logger, string handlerName, long elapsedMilliseconds, string ids);

    [LoggerMessage(LogLevel.Information, "Cancelled {HandlerName} after {ElapsedMilliseconds} ms{Ids}")]
    public static partial void LogHandlerCancelled(
        this ILogger logger, string handlerName, long elapsedMilliseconds, string ids);

    [LoggerMessage(LogLevel.Warning, "Failed in {HandlerName} after {ElapsedMilliseconds} ms{Ids}")]
    public static partial void LogHandlerFailed(
        this ILogger logger, string handlerName, long elapsedMilliseconds, string ids);
}
