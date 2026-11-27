namespace Videomatic.Cli.Videos;

internal static class VideoRoutes
{
    public const string Videos = "videos";

    private const string NamedQuery = "?video=";

    public static string Named(string addressOrId) => Videos + NamedQuery + Uri.EscapeDataString(addressOrId);
}
