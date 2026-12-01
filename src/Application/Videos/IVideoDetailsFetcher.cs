namespace Videomatic.Application.Videos;

/// <summary>Asks the Provider about a video.</summary>
public interface IVideoDetailsFetcher
{
    /// <returns>The details, or an error saying why there are none, such as the video being live.</returns>
    Task<Result<VideoDetails>> FetchAsync(ProviderVideoId providerVideoId, CancellationToken cancellationToken);
}
