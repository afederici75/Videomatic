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

    /// <summary>What the Video notes at these locations say, all in one read.</summary>
    /// <returns>
    /// What each says, by location. A location is left out when no note is there, or what is there is not readable
    /// or has no ID or title.
    /// </returns>
    Task<IReadOnlyDictionary<NoteLocation, NoteContents>> ReadNotesAsync(
        IEnumerable<NoteLocation> locations, CancellationToken cancellationToken);

    /// <summary>Removes a Video note, with anything written in it. One that is already gone is fine.</summary>
    /// <returns>Success, or an error saying why the note is still there.</returns>
    Task<Result> RemoveNoteAsync(NoteLocation noteLocation, CancellationToken cancellationToken);
}
