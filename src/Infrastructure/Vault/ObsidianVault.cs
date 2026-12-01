using Ardalis.Result;
using Microsoft.Extensions.Options;
using Videomatic.Application.Videos;

namespace Videomatic.Infrastructure.Vault;

/// <summary>The Vault as files in a folder.</summary>
internal sealed class ObsidianVault(IOptions<VaultOptions> options) : IVault
{
    private readonly IOptions<VaultOptions> _options = options ?? throw new ArgumentNullException(nameof(options));

    public async Task<Result<NoteLocation>> CreateNoteAsync(
        ProviderVideoId providerVideoId, VideoDetails details, CancellationToken cancellationToken)
    {
        var vault = _options.Value;
        var fileName = providerVideoId.Value + NoteExtension;
        // Written under a hidden name first, so that the note appears whole or not at all.
        var temporary = TemporaryFile.NewPathIn(vault.NotesPath);
        try
        {
            await File.WriteAllTextAsync(temporary, VideoNote.Write(providerVideoId, details), cancellationToken);
            File.Move(temporary, Path.Combine(vault.NotesPath, fileName), overwrite: false);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Result.Error(exception.Message);
        }
        finally
        {
            RemoveIfLeft(temporary);
        }

        return vault.LocationOfNote(fileName);
    }

    private const string NoteExtension = ".md";

    // Without a folder there is nothing to remove, and saying so would hide what went wrong first.
    private static void RemoveIfLeft(string file)
    {
        if (File.Exists(file))
        {
            File.Delete(file);
        }
    }
}
