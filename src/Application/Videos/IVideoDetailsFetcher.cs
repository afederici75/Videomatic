namespace Videomatic.Application.Videos;

/// <summary>Asks the Provider about a video.</summary>
public interface IVideoDetailsFetcher
{
    /// <returns>
    /// The details; an invalid result saying why the video cannot be imported, such as its being live; a
    /// forbidden one if the Provider will never give it, such as a private video; an unavailable one if the
    /// question was cut short from outside, as by Ctrl+C; or an error saying why there are none. The last
    /// three are in the Provider's own words.
    /// </returns>
    Task<Result<VideoDetails>> FetchAsync(ProviderVideoId providerVideoId, CancellationToken cancellationToken);
}
