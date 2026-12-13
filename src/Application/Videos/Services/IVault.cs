namespace Videomatic.Application.Videos.Services;

/// <summary>The Vault, as far as the app writes into it.</summary>
public interface IVault
{
    /// <summary>Writes a new Video note, over no file that is there.</summary>
    /// <returns>
    /// Where the note is, or an error saying why it was not written, such as a file being in its place.
    /// </returns>
    Task<Result<NoteLocation>> CreateNoteAsync(
        ProviderVideoId providerVideoId, VideoDetails details, CancellationToken cancellationToken);

    /// <summary>
    /// What the Video notes say about their videos, all in one read, each only from where the note was last seen.
    /// </summary>
    /// <returns>
    /// The details by Video. A Video is left out when its note is not there, is not readable or has no title.
    /// </returns>
    Task<IReadOnlyDictionary<VideoId, VideoDetails>> ReadDetailsAsync(
        IReadOnlyCollection<Video> videos, CancellationToken cancellationToken);

    /// <summary>Removes a Video note, with anything written in it. One that is already gone is fine.</summary>
    /// <returns>Success, or an error saying why the note is still there.</returns>
    Task<Result> RemoveNoteAsync(NoteLocation noteLocation, CancellationToken cancellationToken);
}
