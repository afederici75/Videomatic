namespace Videomatic.Application.Videos.Specifications;

/// <summary>The Video a Provider knows by that ID.</summary>
internal sealed class VideoByProviderVideoIdSpecification : SingleResultSpecification<Video>
{
    public VideoByProviderVideoIdSpecification(ProviderVideoId providerVideoId) => Query
        .Where(video => video.ProviderVideoId.Provider == providerVideoId.Provider
            && video.ProviderVideoId.Value == providerVideoId.Value);
}
