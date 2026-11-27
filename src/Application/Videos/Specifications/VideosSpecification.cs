namespace Videomatic.Application.Videos.Specifications;

/// <summary>Videos oldest first, for reading only: all of them, or only the one asked for.</summary>
internal sealed class VideosSpecification : Specification<Video>
{
    public VideosSpecification(ProviderVideoId? only = null)
    {
        if (only is not null)
        {
            Query.Where(video =>
                video.ProviderVideoId.Provider == only.Provider && video.ProviderVideoId.Value == only.Value);
        }

        Query.OrderBy(video => video.Id).AsNoTracking();
    }
}
