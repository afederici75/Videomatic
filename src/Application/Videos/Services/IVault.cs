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
}
