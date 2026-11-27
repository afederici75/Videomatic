namespace Videomatic.Application.Videos.Specifications;

/// <summary>The one Video, if any, that a Provider knows by this ID.</summary>
internal sealed class VideoByProviderVideoIdSpecification : Specification<Video>, ISingleResultSpecification<Video>
{
    public VideoByProviderVideoIdSpecification(ProviderVideoId id) => Query.Where(video =>
        video.ProviderVideoId.Provider == id.Provider && video.ProviderVideoId.Value == id.Value);
}
