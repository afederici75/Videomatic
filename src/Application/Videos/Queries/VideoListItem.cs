namespace Videomatic.Application.Videos.Queries;

/// <summary>One Video of a list.</summary>
/// <param name="Title">What its note says; unknown while it has no readable note.</param>
/// <param name="Reason">Why it failed, or why it waits.</param>
public sealed record VideoListItem(
    VideoId Id,
    string Provider,
    string ProviderVideoId,
    string Address,
    string? Title,
    string State,
    string? Reason)
{
    public static VideoListItem From(Video video, string? title, string? reason) => new(
        video.Id,
        video.ProviderVideoId.ProviderName,
        video.ProviderVideoId.Value,
        video.Address,
        title,
        video.State.ToString(),
        reason);
}
