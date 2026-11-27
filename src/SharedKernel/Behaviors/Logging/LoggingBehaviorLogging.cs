namespace Videomatic.SharedKernel.Behaviors.Logging;

internal static partial class LoggingBehaviorLogging
{
    [LoggerMessage("Started {RequestName}")]
    public static partial void LogStarted(this ILogger logger, LogLevel level, string requestName);

    [LoggerMessage("Finished {RequestName} with {Outcome}")]
    public static partial void LogFinished(this ILogger logger, LogLevel level, string requestName, ResultStatus outcome);

    [LoggerMessage("Cancelled {RequestName}")]
    public static partial void LogCancelled(this ILogger logger, LogLevel level, string requestName);

    [LoggerMessage(LogLevel.Error, "Crashed in {RequestName}")]
    public static partial void LogCrashed(this ILogger logger, Exception exception, string requestName);
}
