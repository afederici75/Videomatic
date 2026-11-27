using Videomatic.Domain.Videos;

namespace Videomatic.Api.Videos;

/// <summary>A Video as clients see it.</summary>
public sealed record VideoResponse(int Id, string Provider, string ProviderVideoId, string Address, string State)
{
    public static VideoResponse From(Video video) => new(
        video.Id.Value,
        video.ProviderVideoId.ProviderName,
        video.ProviderVideoId.Value,
        video.Address,
        video.State.ToString());
}
