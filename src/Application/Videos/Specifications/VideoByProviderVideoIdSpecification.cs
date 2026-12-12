namespace Videomatic.Application.Videos.Specifications;

/// <summary>The Video a Provider knows by this ID.</summary>
internal sealed class VideoByProviderVideoIdSpecification : SingleResultSpecification<Video>
{
    public VideoByProviderVideoIdSpecification(ProviderVideoId providerVideoId) =>
        Query.Where(video => video.ProviderVideoId == providerVideoId);
}
