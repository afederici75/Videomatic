namespace Videomatic.Application.Videos.EventHandlers;

internal static partial class VideoEventHandlerLogging
{
    [LoggerMessage(LogLevel.Information, "Video {VideoId} ({Provider} {ProviderVideoId}) was created")]
    public static partial void LogVideoCreated(this ILogger logger, VideoId videoId, Provider provider, string providerVideoId);

    [LoggerMessage(LogLevel.Information, "Video {VideoId} ({Provider} {ProviderVideoId}) was submitted again")]
    public static partial void LogVideoSubmitted(this ILogger logger, VideoId videoId, Provider provider, string providerVideoId);

    [LoggerMessage(LogLevel.Information, "Video {VideoId} ({Provider} {ProviderVideoId}) has its details")]
    public static partial void LogVideoDetailsFetched(this ILogger logger, VideoId videoId, Provider provider, string providerVideoId);

    [LoggerMessage(LogLevel.Information, "Video {VideoId} ({Provider} {ProviderVideoId}) has its audio")]
    public static partial void LogAudioDownloaded(this ILogger logger, VideoId videoId, Provider provider, string providerVideoId);

    [LoggerMessage(LogLevel.Information, "Video {VideoId} ({Provider} {ProviderVideoId}) has its Transcript")]
    public static partial void LogVideoTranscribed(this ILogger logger, VideoId videoId, Provider provider, string providerVideoId);

    [LoggerMessage(LogLevel.Information, "Video {VideoId} ({Provider} {ProviderVideoId}) failed")]
    public static partial void LogVideoFailed(this ILogger logger, VideoId videoId, Provider provider, string providerVideoId);

    [LoggerMessage(LogLevel.Information, "Video {VideoId} ({Provider} {ProviderVideoId}) is being Deleted")]
    public static partial void LogVideoDeleting(this ILogger logger, VideoId videoId, Provider provider, string providerVideoId);

    [LoggerMessage(LogLevel.Information, "Video {VideoId} ({Provider} {ProviderVideoId}) was Deleted")]
    public static partial void LogVideoDeleted(this ILogger logger, VideoId videoId, Provider provider, string providerVideoId);

    [LoggerMessage(LogLevel.Information, "Job {JobId} of Video {VideoId} ({Provider} {ProviderVideoId}) started an attempt")]
    public static partial void LogJobClaimed(this ILogger logger, JobId jobId, VideoId videoId, Provider provider, string providerVideoId);

    [LoggerMessage(LogLevel.Information, "Job {JobId} of Video {VideoId} ({Provider} {ProviderVideoId}) failed an attempt")]
    public static partial void LogJobAttemptFailed(this ILogger logger, JobId jobId, VideoId videoId, Provider provider, string providerVideoId);

    [LoggerMessage(LogLevel.Information, "Job {JobId} of Video {VideoId} ({Provider} {ProviderVideoId}) gave up")]
    public static partial void LogJobGaveUp(this ILogger logger, JobId jobId, VideoId videoId, Provider provider, string providerVideoId);

    [LoggerMessage(LogLevel.Information, "Job {JobId} of Video {VideoId} ({Provider} {ProviderVideoId}) was released")]
    public static partial void LogJobReleased(this ILogger logger, JobId jobId, VideoId videoId, Provider provider, string providerVideoId);

    [LoggerMessage(LogLevel.Information, "Video {VideoId} was not failed, as it is {State} and its Import did not stop there")]
    public static partial void LogFailingNotWanted(this ILogger logger, VideoId videoId, VideoState state);
}
