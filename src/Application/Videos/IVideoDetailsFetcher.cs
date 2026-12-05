namespace Videomatic.Application.Videos;

/// <summary>Asks the Provider about a video.</summary>
public interface IVideoDetailsFetcher
{
    /// <returns>
    /// The details; an invalid result saying why the video cannot be imported, such as its being live; or an
    /// error saying why there are none, in the Provider's own words.
    /// </returns>
    Task<Result<VideoDetails>> FetchAsync(ProviderVideoId providerVideoId, CancellationToken cancellationToken);
}
