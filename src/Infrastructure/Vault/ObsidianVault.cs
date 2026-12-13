using Ardalis.Result;
using Microsoft.Extensions.Options;

namespace Videomatic.Infrastructure.Vault;

/// <summary>The Vault as files in a folder.</summary>
internal sealed class ObsidianVault(IOptions<VaultOptions> options) : IVault
{
    private readonly IOptions<VaultOptions> _options = options ?? throw new ArgumentNullException(nameof(options));

    public async Task<Result<NoteLocation>> CreateNoteAsync(
        ProviderVideoId providerVideoId, VideoDetails details, CancellationToken cancellationToken)
    {
        var vault = _options.Value;
        try
        {
            await SetAsideOldNotesAsync(vault.NotesPath, providerVideoId, cancellationToken);
            var fileName = NoteFileName.For(details.Title, providerVideoId.Value, NamesIn(vault.NotesPath));
            await WriteAsync(vault.NotesPath, fileName, VideoNote.Write(providerVideoId, details), cancellationToken);
            return vault.LocationOfNote(fileName);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Result.Error(exception.Message);
        }
    }

    public Task<Result> RemoveNoteAsync(NoteLocation noteLocation, CancellationToken cancellationToken)
    {
        try
        {
            // Says nothing if the note is already gone.
            File.Delete(_options.Value.PathOf(noteLocation));
            return Task.FromResult(Result.Success());
        }
        catch (DirectoryNotFoundException)
        {
            // Its folder went with it, unless the whole Vault is out of reach.
            return Task.FromResult(Directory.Exists(System.IO.Path.Combine(_options.Value.Path, VaultOptions.ObsidianFolder))
                ? Result.Success()
                : Result.Error("The Vault cannot be reached."));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return Task.FromResult(Result.Error(exception.Message));
        }
    }

    public async Task<IReadOnlyDictionary<VideoId, VideoDetails>> ReadDetailsAsync(
        IReadOnlyCollection<Video> videos, CancellationToken cancellationToken)
    {
        var read = new Dictionary<VideoId, VideoDetails>();
        foreach (var video in videos)
        {
            if (video.NoteLocation is { } location
                && await ReadDetailsAsync(video.ProviderVideoId, location, cancellationToken) is { } details)
            {
                read.Add(video.Id, details);
            }
        }

        return read;
    }

    private async Task<VideoDetails?> ReadDetailsAsync(
        ProviderVideoId providerVideoId, NoteLocation noteLocation, CancellationToken cancellationToken)
    {
        try
        {
            var note = await ReadIfThereAsync(_options.Value.PathOf(noteLocation), cancellationToken);
            var properties = note is null ? null : NoteProperties.Read(note);
            return properties?.Id == providerVideoId.Value ? properties.ToDetails() : null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // A copy is written before the note is removed, so that a stop in between leaves an extra old note
    // rather than none.
    private static async Task SetAsideOldNotesAsync(
        string folder, ProviderVideoId providerVideoId, CancellationToken cancellationToken)
    {
        foreach (var file in Directory.GetFiles(folder, AnyNote))
        {
            var note = await ReadIfThereAsync(file, cancellationToken);
            var setAside = note is null ? null : OldNote.SetAside(note, providerVideoId);
            if (setAside is null)
            {
                continue;
            }

            var fileName = NoteFileName.ForOld(Path.GetFileName(file), NamesIn(folder));
            await WriteAsync(folder, fileName, setAside, cancellationToken);
            File.Delete(file);
        }
    }

    // A note can go between the folder being listed and being read, as Obsidian and sync change it.
    private static async Task<string?> ReadIfThereAsync(string file, CancellationToken cancellationToken)
    {
        try
        {
            return await File.ReadAllTextAsync(file, cancellationToken);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    // Under a hidden name first, so that the note appears whole or not at all, and over nothing that
    // appeared since the names were read.
    private static async Task WriteAsync(string folder, string fileName, string note, CancellationToken cancellationToken)
    {
        var temporary = TemporaryFile.NewPathIn(folder);
        try
        {
            await File.WriteAllTextAsync(temporary, note, cancellationToken);
            File.Move(temporary, Path.Combine(folder, fileName), overwrite: false);
        }
        finally
        {
            RemoveIfLeft(temporary);
        }
    }

    private const string AnyNote = "*" + NoteFileName.Extension;

    private static HashSet<string> NamesIn(string folder) => Directory.EnumerateFileSystemEntries(folder)
        .Select(entry => Path.GetFileName(entry))
        .ToHashSet(StringComparer.OrdinalIgnoreCase);

    // Without a folder there is nothing to remove, and saying so would hide what went wrong first.
    private static void RemoveIfLeft(string file)
    {
        if (File.Exists(file))
        {
            File.Delete(file);
        }
    }
}
