namespace Videomatic.Cli.Videos;

internal static class VideoRoutes
{
    public const string Videos = "videos";

    public static string Named(VideoId id) => $"{Videos}/{id}";
}
