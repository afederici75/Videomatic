namespace Videomatic.Application.Videos.Services;

/// <summary>Brings a video's audio from the Provider to the audio folder.</summary>
public interface IAudioDownloader
{
    /// <param name="providerVideoId">Which video.</param>
    /// <param name="progress">Told how far it has got, in whole percent, each time that changes.</param>
    /// <param name="cancellationToken">Stops the download, and what it started with it.</param>
    /// <returns>
    /// Success once the audio file is in the audio folder, named after the video's ID; an invalid result saying
    /// why the Provider will never give it; or an error saying why it failed this time, in the Provider's own words.
    /// </returns>
    Task<Result> DownloadAsync(
        ProviderVideoId providerVideoId, Func<int, Task> progress, CancellationToken cancellationToken);
}
