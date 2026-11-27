using System.Globalization;
using Videomatic.Domain.Videos.ValueObjects;

namespace Videomatic.Cli.Videos;

internal static class VideoRoutes
{
    public const string Videos = "videos";

    private const string NamedQuery = "?video=";

    public static string One(VideoId id) => string.Create(CultureInfo.InvariantCulture, $"{Videos}/{id.Value}");

    public static string Named(string addressOrId) => Videos + NamedQuery + Uri.EscapeDataString(addressOrId);
}
