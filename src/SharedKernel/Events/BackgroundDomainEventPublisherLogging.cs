namespace Videomatic.SharedKernel.Events;

internal static partial class BackgroundDomainEventPublisherLogging
{
    [LoggerMessage(LogLevel.Information, "Publishing {EventName} #{OutboxMessageId}, attempt {Attempt} of {MaxAttempts}{Ids}")]
    public static partial void LogPublishing(
        this ILogger logger, string eventName, OutboxMessageId outboxMessageId, int attempt, int maxAttempts, string ids);

    [LoggerMessage(LogLevel.Information, "Published {EventName} #{OutboxMessageId} in {ElapsedMilliseconds} ms{Ids}")]
    public static partial void LogPublished(
        this ILogger logger, string eventName, OutboxMessageId outboxMessageId, long elapsedMilliseconds, string ids);

    [LoggerMessage(
        LogLevel.Warning,
        "Could not publish {EventName} #{OutboxMessageId} at attempt {Attempt} of {MaxAttempts}, after {ElapsedMilliseconds} ms; it will be tried again{Ids}")]
    public static partial void LogToBeTriedAgain(
        this ILogger logger, Exception exception, string eventName, OutboxMessageId outboxMessageId, int attempt,
        int maxAttempts, long elapsedMilliseconds, string ids);

    [LoggerMessage(
        LogLevel.Error,
        "Gave up publishing {EventName} #{OutboxMessageId} after {Attempt} attempts, the last after {ElapsedMilliseconds} ms{Ids}")]
    public static partial void LogGivenUp(
        this ILogger logger, Exception exception, string eventName, OutboxMessageId outboxMessageId, int attempt,
        long elapsedMilliseconds, string ids);

    [LoggerMessage(LogLevel.Error, "Could not publish the waiting events; they will be tried again")]
    public static partial void LogPublishingInterrupted(this ILogger logger, Exception exception);
}
