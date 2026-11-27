namespace Videomatic.Application.Videos.Specifications;

/// <summary>Videos oldest first, for reading only: all of them, or the one a Provider knows by an ID.</summary>
internal sealed class VideosSpecification : Specification<Video>
{
    public VideosSpecification(ProviderVideoId? providerVideoId = null)
    {
        if (providerVideoId is not null)
        {
            Query.Where(video => video.ProviderVideoId.Provider == providerVideoId.Provider
                && video.ProviderVideoId.Value == providerVideoId.Value);
        }

        Query.OrderBy(video => video.Id).AsNoTracking();
    }
}
