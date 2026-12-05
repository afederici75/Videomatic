namespace Videomatic.Application.Videos.Services;

/// <summary>
/// What the app asks of a Provider, such as YouTube. Each Provider answers in its own way, so the Jobs
/// stay the same whichever site a video comes from.
/// </summary>
public interface IVideoProvider
{
    /// <returns>
    /// The details; an invalid result saying why the video cannot be imported, such as its being live; a
    /// forbidden one if the Provider will never give it, such as a private video; an unavailable one if the
    /// question was cut short from outside, as by Ctrl+C; or an error saying why there are none. The last
    /// three are in the Provider's own words.
    /// </returns>
    Task<Result<VideoDetails>> FetchDetailsAsync(ProviderVideoId providerVideoId, CancellationToken cancellationToken);
}
