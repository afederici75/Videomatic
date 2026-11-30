namespace Videomatic.Application.Videos;

internal static partial class DetailsJobWorkerLogging
{
    [LoggerMessage(LogLevel.Error, "The worker of the details Jobs was interrupted and carries on")]
    public static partial void LogWorkerInterrupted(this ILogger logger, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Job {JobId} of Video {VideoId} ({Provider} {ProviderVideoId}) has no saved trace, so attempt {Attempt} starts a new one")]
    public static partial void LogJobWithoutTrace(
        this ILogger logger, JobId jobId, VideoId videoId, Provider provider, string providerVideoId, int attempt);

    [LoggerMessage(LogLevel.Information, "Started attempt {Attempt} of Job {JobId} of Video {VideoId} ({Provider} {ProviderVideoId})")]
    public static partial void LogAttemptStarted(
        this ILogger logger, int attempt, JobId jobId, VideoId videoId, Provider provider, string providerVideoId);

    [LoggerMessage(LogLevel.Information, "Finished attempt {Attempt} of Job {JobId} of Video {VideoId} ({Provider} {ProviderVideoId}) in {ElapsedMilliseconds} ms")]
    public static partial void LogAttemptFinished(
        this ILogger logger, int attempt, JobId jobId, VideoId videoId, Provider provider, string providerVideoId, long elapsedMilliseconds);

    [LoggerMessage(LogLevel.Warning, "Attempt {Attempt} of Job {JobId} of Video {VideoId} ({Provider} {ProviderVideoId}) failed after {ElapsedMilliseconds} ms and will be tried again: {Error}")]
    public static partial void LogAttemptToBeTriedAgain(
        this ILogger logger, int attempt, JobId jobId, VideoId videoId, Provider provider, string providerVideoId, long elapsedMilliseconds, string error);

    [LoggerMessage(LogLevel.Error, "Attempt {Attempt} of Job {JobId} of Video {VideoId} ({Provider} {ProviderVideoId}) failed after {ElapsedMilliseconds} ms, and the Job gave up: {Error}")]
    public static partial void LogAttemptGaveUp(
        this ILogger logger, int attempt, JobId jobId, VideoId videoId, Provider provider, string providerVideoId, long elapsedMilliseconds, string error);
}
