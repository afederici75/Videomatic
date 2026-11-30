namespace Videomatic.SharedKernel.Events;

internal static partial class PublishedDomainEventRemovalLogging
{
    [LoggerMessage(LogLevel.Information, "Removed events published over {DaysKept} days ago: {Count}")]
    public static partial void LogRemoved(this ILogger logger, int daysKept, int count);

    [LoggerMessage(LogLevel.Error, "Could not remove the old published events; it will be tried again")]
    public static partial void LogRemovalFailed(this ILogger logger, Exception exception);
}
