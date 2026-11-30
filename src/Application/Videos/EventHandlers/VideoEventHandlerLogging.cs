namespace Videomatic.Application.Videos.EventHandlers;

internal static partial class VideoEventHandlerLogging
{
    [LoggerMessage(LogLevel.Information, "Video {VideoId} was created")]
    public static partial void LogVideoCreated(this ILogger logger, VideoId videoId);

    [LoggerMessage(LogLevel.Information, "Video {VideoId} was submitted again")]
    public static partial void LogVideoSubmitted(this ILogger logger, VideoId videoId);

    [LoggerMessage(LogLevel.Information, "Video {VideoId} has its details")]
    public static partial void LogVideoDetailsFetched(this ILogger logger, VideoId videoId);

    [LoggerMessage(LogLevel.Information, "Video {VideoId} has its audio")]
    public static partial void LogAudioDownloaded(this ILogger logger, VideoId videoId);

    [LoggerMessage(LogLevel.Information, "Video {VideoId} has its Transcript")]
    public static partial void LogVideoTranscribed(this ILogger logger, VideoId videoId);

    [LoggerMessage(LogLevel.Information, "Video {VideoId} failed")]
    public static partial void LogVideoFailed(this ILogger logger, VideoId videoId);

    [LoggerMessage(LogLevel.Information, "Video {VideoId} is being Deleted")]
    public static partial void LogVideoDeleting(this ILogger logger, VideoId videoId);

    [LoggerMessage(LogLevel.Information, "Video {VideoId} was Deleted")]
    public static partial void LogVideoDeleted(this ILogger logger, VideoId videoId);

    [LoggerMessage(LogLevel.Information, "Job {JobId} of Video {VideoId} started an attempt")]
    public static partial void LogJobClaimed(this ILogger logger, JobId jobId, VideoId videoId);

    [LoggerMessage(LogLevel.Information, "Job {JobId} of Video {VideoId} failed an attempt")]
    public static partial void LogJobAttemptFailed(this ILogger logger, JobId jobId, VideoId videoId);

    [LoggerMessage(LogLevel.Information, "Job {JobId} of Video {VideoId} gave up")]
    public static partial void LogJobGaveUp(this ILogger logger, JobId jobId, VideoId videoId);

    [LoggerMessage(LogLevel.Information, "Job {JobId} of Video {VideoId} was released")]
    public static partial void LogJobReleased(this ILogger logger, JobId jobId, VideoId videoId);
}
