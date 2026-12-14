namespace Videomatic.Application.Videos.Services;

/// <summary>What a Video note says.</summary>
/// <param name="ProviderVideoId">The Provider's ID of the video it is a note of.</param>
/// <param name="Details">What it says about that video.</param>
public sealed record NoteContents(string ProviderVideoId, VideoDetails Details);
