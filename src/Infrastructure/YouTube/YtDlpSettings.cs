using Microsoft.Extensions.Configuration;

namespace Videomatic.Infrastructure.YouTube;

/// <summary>Where the <c>yt-dlp</c> program is.</summary>
internal sealed record YtDlpSettings(string Path)
{
    public const string PathKey = "YtDlp:Path";

    private const string OnThePath = "yt-dlp";

    public static YtDlpSettings Read(IConfiguration configuration) => new(
        configuration[PathKey] is { } path && !string.IsNullOrWhiteSpace(path) ? path : OnThePath);
}
