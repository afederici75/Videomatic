namespace Videomatic.SharedKernel.Events;

internal static partial class BackgroundDomainEventPublisherLogging
{
    [LoggerMessage(LogLevel.Debug, "Published {EventName} (saved event {OutboxMessageId})")]
    public static partial void LogPublished(this ILogger logger, string eventName, OutboxMessageId outboxMessageId);

    [LoggerMessage(
        LogLevel.Warning,
        "Could not publish {EventName} (saved event {OutboxMessageId}) at attempt {Attempt}; it will be tried again")]
    public static partial void LogToBeTriedAgain(
        this ILogger logger, Exception exception, string eventName, OutboxMessageId outboxMessageId, int attempt);

    [LoggerMessage(
        LogLevel.Error,
        "Gave up publishing {EventName} (saved event {OutboxMessageId}) after {Attempt} attempts")]
    public static partial void LogGivenUp(
        this ILogger logger, Exception exception, string eventName, OutboxMessageId outboxMessageId, int attempt);

    [LoggerMessage(LogLevel.Error, "Could not publish the waiting events; they will be tried again")]
    public static partial void LogPublishingInterrupted(this ILogger logger, Exception exception);
}
