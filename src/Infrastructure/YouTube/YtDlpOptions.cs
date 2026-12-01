namespace Videomatic.Infrastructure.YouTube;

/// <summary>Where the <c>yt-dlp</c> program is.</summary>
internal sealed class YtDlpOptions
{
    /// <summary>The part of the settings these come from.</summary>
    public const string SectionName = "YtDlp";

    /// <summary>A full path, or a name looked for on the system's path.</summary>
    public string Path { get; init; } = "yt-dlp";
}
