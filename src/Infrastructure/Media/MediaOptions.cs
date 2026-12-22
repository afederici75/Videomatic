namespace Videomatic.Infrastructure.Media;

/// <summary>Where the app keeps what it downloads, in folders the person mounts, such as <c>/audio</c>.</summary>
internal sealed class MediaOptions
{
    /// <summary>The part of the settings these come from.</summary>
    public const string SectionName = "Media";

    /// <summary>The setting for <see cref="AudioPath"/>, as the person finds it.</summary>
    public const string AudioPathKey = $"{SectionName}:{nameof(AudioPath)}";

    /// <summary>The folder for audio. Empty by default, as the app cannot guess it.</summary>
    public string AudioPath { get; init; } = string.Empty;
}
