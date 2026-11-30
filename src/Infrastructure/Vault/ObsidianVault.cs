using Ardalis.Result;
using Microsoft.Extensions.Options;
using Videomatic.Application.Videos;

namespace Videomatic.Infrastructure.Vault;

/// <summary>The Vault as files in a folder.</summary>
internal sealed class ObsidianVault(IOptions<VaultOptions> options) : IVault
{
    private readonly IOptions<VaultOptions> _options = options ?? throw new ArgumentNullException(nameof(options));

    public async Task<Result<NoteLocation>> CreateNoteAsync(
        ProviderVideoId providerVideoId, CancellationToken cancellationToken)
    {
        var vault = _options.Value;
        var fileName = providerVideoId.Value + NoteExtension;
        // Written under a hidden name first, so that the note appears whole or not at all.
        var temporary = TemporaryFile.NewPathIn(vault.NotesPath);
        try
        {
            await File.WriteAllTextAsync(temporary, BareNote(providerVideoId), cancellationToken);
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

    private const string IdProperty = "videomatic_id";

    // The same line ending on every computer the Vault is synced to. Quoted, so that an ID made of digits
    // is still text.
    private static string BareNote(ProviderVideoId providerVideoId) =>
        $"---\n{IdProperty}: \"{providerVideoId.Value}\"\n---\n";

    // Without a folder there is nothing to remove, and saying so would hide what went wrong first.
    private static void RemoveIfLeft(string file)
    {
        if (File.Exists(file))
        {
            File.Delete(file);
        }
    }
}
