namespace Videomatic.Application.Videos.Specifications;

/// <summary>The Video a Provider knows by an ID, ready to be changed.</summary>
internal sealed class VideoByProviderIdSpecification : Specification<Video>, ISingleResultSpecification<Video>
{
    public VideoByProviderIdSpecification(ProviderVideoId providerVideoId) =>
        Query.Where(video => video.ProviderVideoId.Provider == providerVideoId.Provider
            && video.ProviderVideoId.Value == providerVideoId.Value);
}
