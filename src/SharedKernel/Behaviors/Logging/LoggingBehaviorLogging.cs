namespace Videomatic.SharedKernel.Behaviors.Logging;

internal static partial class LoggingBehaviorLogging
{
    [LoggerMessage("Started {RequestName} for {UserName}{Ids}")]
    public static partial void LogStarted(
        this ILogger logger, LogLevel level, string requestName, string userName, string ids);

    [LoggerMessage("Finished {RequestName} with {Outcome} in {ElapsedMilliseconds} ms{Ids}")]
    public static partial void LogFinished(
        this ILogger logger, LogLevel level, string requestName, ResultStatus outcome, long elapsedMilliseconds, string ids);

    [LoggerMessage(LogLevel.Warning, "Finished {RequestName} with {Outcome} in {ElapsedMilliseconds} ms{Ids}: {Reason}")]
    public static partial void LogRefused(
        this ILogger logger, string requestName, ResultStatus outcome, long elapsedMilliseconds, string ids, string reason);

    [LoggerMessage("Cancelled {RequestName} after {ElapsedMilliseconds} ms{Ids}")]
    public static partial void LogCancelled(
        this ILogger logger, LogLevel level, string requestName, long elapsedMilliseconds, string ids);

    [LoggerMessage(LogLevel.Error, "Crashed in {RequestName} after {ElapsedMilliseconds} ms{Ids}")]
    public static partial void LogCrashed(
        this ILogger logger, Exception exception, string requestName, long elapsedMilliseconds, string ids);
}
