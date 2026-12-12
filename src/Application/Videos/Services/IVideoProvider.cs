namespace Videomatic.Application.Videos.Services;

/// <summary>Asks the Provider about a video.</summary>
public interface IVideoProvider
{
    /// <returns>
    /// The details; an invalid result saying why the video cannot be imported, such as its being live; or an
    /// error saying why there are none, in the Provider's own words.
    /// </returns>
    Task<Result<VideoDetails>> FetchDetailsAsync(
        ProviderVideoId providerVideoId, CancellationToken cancellationToken);
}
