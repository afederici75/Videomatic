namespace Videomatic.Application.Videos.Queries;

/// <summary>One Video of a list.</summary>
public sealed record VideoListItem(VideoId Id, string Provider, string ProviderVideoId, string Address, string State)
{
    public static VideoListItem From(Video video) => new(
        video.Id,
        video.ProviderVideoId.ProviderName,
        video.ProviderVideoId.Value,
        video.ProviderVideoId.ToAddress(),
        video.State.ToString());
}
