namespace Videomatic.Application.Videos.EventHandlers;

internal static partial class VideoEventHandlerLogging
{
    [LoggerMessage(LogLevel.Information, "Video {VideoId} was not found, so there is nothing to fail")]
    public static partial void LogVideoGone(this ILogger logger, VideoId videoId);

    [LoggerMessage(LogLevel.Information, "Video {VideoId} was not failed, as it is {State} and its Import did not stop there")]
    public static partial void LogFailingNotWanted(this ILogger logger, VideoId videoId, VideoState state);
}
