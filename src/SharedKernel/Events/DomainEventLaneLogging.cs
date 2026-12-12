namespace Videomatic.SharedKernel.Events;

internal static partial class DomainEventLaneLogging
{
    [LoggerMessage(
        LogLevel.Warning,
        "Could not publish {EventName} #{OutboxMessageId} at attempt {Attempt} of {MaxAttempts}, after {ElapsedMilliseconds} ms; it will be tried again")]
    public static partial void LogToBeTriedAgain(
        this ILogger logger, Exception exception, string eventName, OutboxMessageId outboxMessageId, int attempt,
        int maxAttempts, long elapsedMilliseconds);

    [LoggerMessage(
        LogLevel.Error,
        "Gave up publishing {EventName} #{OutboxMessageId} after {Attempt} attempts, the last after {ElapsedMilliseconds} ms")]
    public static partial void LogGivenUp(
        this ILogger logger, Exception exception, string eventName, OutboxMessageId outboxMessageId, int attempt,
        long elapsedMilliseconds);

    [LoggerMessage(LogLevel.Error, "Could not publish the events of the {LaneName} lane; they will be tried again")]
    public static partial void LogPublishingInterrupted(this ILogger logger, Exception exception, string laneName);

    [LoggerMessage(
        LogLevel.Information,
        "Stopped {EventName} #{OutboxMessageId} in the {LaneName} lane, as its work is no longer wanted")]
    public static partial void LogNoLongerWanted(
        this ILogger logger, string eventName, OutboxMessageId outboxMessageId, string laneName);

    [LoggerMessage(
        LogLevel.Warning,
        "Could not hand back the work of {EventName} #{OutboxMessageId} as the app stopped; its hold will run out")]
    public static partial void LogReleaseFailed(
        this ILogger logger, Exception exception, string eventName, OutboxMessageId outboxMessageId);

    [LoggerMessage(LogLevel.Warning, "Could not renew the hold on {EventName} #{OutboxMessageId}; it will be tried again")]
    public static partial void LogRenewalFailed(
        this ILogger logger, Exception exception, string eventName, OutboxMessageId outboxMessageId);
}
