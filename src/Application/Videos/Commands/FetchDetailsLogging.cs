namespace Videomatic.Application.Videos.Commands;

internal static partial class FetchDetailsLogging
{
    [LoggerMessage(LogLevel.Information, "The details of Video {VideoId} were not fetched, as it is {State}")]
    public static partial void LogDetailsNotWanted(this ILogger logger, VideoId videoId, VideoState state);
}
