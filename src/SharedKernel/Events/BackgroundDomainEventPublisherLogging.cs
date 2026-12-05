namespace Videomatic.SharedKernel.Events;

internal static partial class BackgroundDomainEventPublisherLogging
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

    [LoggerMessage(LogLevel.Error, "Could not publish the waiting events; they will be tried again")]
    public static partial void LogPublishingInterrupted(this ILogger logger, Exception exception);
}
