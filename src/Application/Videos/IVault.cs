namespace Videomatic.Application.Videos;

/// <summary>
/// The Vault as the app uses it: the Video notes in it, and the Vault folder the app writes into. A
/// Vault out of reach is answered as unavailable, with the reason, and never as one without notes.
/// </summary>
public interface IVault
{
    /// <summary>Whether the Vault can be read and written right now.</summary>
    Result Check();

    bool HasVaultFolder();

    /// <summary>Whether the folder the notes go in is there, inside the Vault folder.</summary>
    bool HasNotesFolder();

    /// <summary>Creates the Vault folder and the folder for the notes, whichever are missing.</summary>
    Result CreateFolders();

    /// <summary>
    /// Finds a Video note anywhere in the Vault by the Provider's ID, looking first where it was last
    /// seen. One in the trash does not count.
    /// </summary>
    /// <returns>Where it is, or not found.</returns>
    Task<Result<NoteLocation>> FindNote(
        ProviderVideoId providerVideoId, NoteLocation? lastSeen, CancellationToken cancellationToken);

    /// <summary>The videos that have a Video note anywhere in the Vault.</summary>
    Task<Result<IReadOnlySet<ProviderVideoId>>> FindNotes(CancellationToken cancellationToken);

    /// <summary>Writes a new Video note, named after the title, over no file that is there.</summary>
    Task<Result<NoteLocation>> CreateNote(
        ProviderVideoId providerVideoId, string address, VideoDetails details, CancellationToken cancellationToken);

    /// <summary>Removes a Video note for good. One that is already gone counts as removed.</summary>
    Task<Result> RemoveNote(
        ProviderVideoId providerVideoId, NoteLocation? lastSeen, CancellationToken cancellationToken);

    /// <summary>The title in a Video note, read only from where it was last seen.</summary>
    /// <returns>The title, or not found.</returns>
    Task<Result<string>> ReadTitle(
        ProviderVideoId providerVideoId, NoteLocation location, CancellationToken cancellationToken);
}
