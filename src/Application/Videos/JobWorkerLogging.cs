namespace Videomatic.Application.Videos;

internal static partial class JobWorkerLogging
{
    [LoggerMessage(LogLevel.Error, "The worker of the {Kind} Jobs was interrupted and carries on")]
    public static partial void LogWorkerInterrupted(this ILogger logger, JobKind kind, Exception exception);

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

    [LoggerMessage(LogLevel.Information, "Attempt {Attempt} of Job {JobId} of Video {VideoId} ({Provider} {ProviderVideoId}) was handed back unused: {Reason}")]
    public static partial void LogAttemptHandedBack(
        this ILogger logger, int attempt, JobId jobId, VideoId videoId, Provider provider, string providerVideoId, string reason);

    [LoggerMessage(LogLevel.Error, "Job {JobId} of Video {VideoId} ({Provider} {ProviderVideoId}) gave up, as the app stopped during its last attempt")]
    public static partial void LogGaveUpAfterStop(
        this ILogger logger, JobId jobId, VideoId videoId, Provider provider, string providerVideoId);

    [LoggerMessage(LogLevel.Warning, "How the attempt at the {Kind} Job of Video {VideoId} went could not be saved, and will be saved again")]
    public static partial void LogOutcomeToBeSavedAgain(this ILogger logger, JobKind kind, VideoId videoId, Exception exception);

    [LoggerMessage(LogLevel.Information, "How the attempt at the {Kind} Job of Video {VideoId} went was not saved, as the Video changed meanwhile: {Reason}")]
    public static partial void LogOutcomeNotWanted(this ILogger logger, JobKind kind, VideoId videoId, string reason);

    [LoggerMessage(LogLevel.Warning, "The claim on the {Kind} Job of Video {VideoId} could not be renewed")]
    public static partial void LogLeaseNotRenewed(this ILogger logger, JobKind kind, VideoId videoId, Exception exception);
}
