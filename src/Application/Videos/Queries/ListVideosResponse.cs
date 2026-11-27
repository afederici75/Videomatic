namespace Videomatic.Application.Videos.Queries;

/// <summary>One Video of a list.</summary>
public sealed record ListVideosResponse(
    int Id, string Provider, string ProviderVideoId, string Address, string State)
{
    public static ListVideosResponse From(Video video) => new(
        video.Id.Value,
        video.ProviderVideoId.ProviderName,
        video.ProviderVideoId.Value,
        video.Address,
        video.State.ToString());
}
