namespace Videomatic.Application.Videos;

internal static partial class DetailsJobWorkerLogging
{
    [LoggerMessage(LogLevel.Error, "The worker of the details Jobs was interrupted and carries on")]
    public static partial void LogWorkerInterrupted(this ILogger logger, Exception exception);
}
