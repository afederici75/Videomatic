namespace Videomatic.Application.Videos;

/// <summary>Asks the Provider about a video.</summary>
public interface IVideoDetailsFetcher
{
    /// <returns>
    /// The details; or an invalid result when the video cannot be imported however often it is asked
    /// for, such as a private or live one; or an error when asking again may work.
    /// </returns>
    Task<Result<VideoDetails>> Fetch(
        ProviderVideoId providerVideoId, string address, CancellationToken cancellationToken);
}
