namespace Videomatic.Application.Videos;

/// <summary>The Vault, as far as the app writes into it.</summary>
public interface IVault
{
    /// <summary>Writes a new Video note, over no file that is there.</summary>
    /// <returns>Where the note is.</returns>
    /// <exception cref="IOException">It cannot be written, or a file is in its place.</exception>
    /// <exception cref="UnauthorizedAccessException">The app may not write it.</exception>
    Task<NoteLocation> CreateNoteAsync(ProviderVideoId providerVideoId, CancellationToken cancellationToken);
}
