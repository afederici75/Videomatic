namespace Videomatic.Infrastructure.Vault;

/// <summary>
/// The Vault as files in a folder. A folder counts as the Vault only while it holds Obsidian's own
/// folder, so that the empty one a disconnected drive may leave behind is never taken for it. Nothing
/// is ever written to Obsidian's folder.
/// </summary>
internal sealed class ObsidianVault(VaultSettings settings) : IVault
{
    private const string ObsidianFolder = ".obsidian";
    private const string NotesFolder = "Videos";
    private const string TemporaryPrefix = ".videomatic-";
    private const string TemporarySuffix = ".tmp";
    private const string AnyNote = "*" + NoteFileName.Extension;

    private static readonly EnumerationOptions InOneFolder = new()
    {
        IgnoreInaccessible = false,
        MatchCasing = MatchCasing.CaseInsensitive,
        // Which on this system means names that start with a dot, the trash among them.
        AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
    };

    private readonly VaultSettings _settings = settings ?? throw new ArgumentNullException(nameof(settings));

    private string Root => _settings.Path;

    private string FolderPath => Path.Combine(Root, _settings.Folder);

    private string NotesPath => Path.Combine(FolderPath, NotesFolder);

    public Result Check()
    {
        var problem = FindProblem();
        return problem is null ? Result.Success() : OutOfReach(problem);
    }

    public bool HasVaultFolder() => Directory.Exists(FolderPath);

    public bool HasNotesFolder() => Directory.Exists(NotesPath);

    public Result CreateFolders()
    {
        var vault = Check();
        if (!vault.IsSuccessful())
        {
            return vault;
        }

        try
        {
            Directory.CreateDirectory(NotesPath);
            return Result.Success();
        }
        catch (Exception exception) when (IsFileTrouble(exception))
        {
            return OutOfReach(exception.Message);
        }
    }

    public async Task<Result<NoteLocation>> FindNote(
        ProviderVideoId providerVideoId, NoteLocation? lastSeen, CancellationToken cancellationToken)
    {
        var vault = Check();
        if (!vault.IsSuccessful())
        {
            return Result.Unavailable([.. vault.Errors]);
        }

        try
        {
            if (lastSeen is not null && await Carries(FullPath(lastSeen), providerVideoId, cancellationToken))
            {
                return lastSeen;
            }

            foreach (var file in Notes())
            {
                if (await Carries(file, providerVideoId, cancellationToken))
                {
                    return Location(file);
                }
            }

            return Result.NotFound();
        }
        catch (Exception exception) when (IsFileTrouble(exception))
        {
            return Result.Unavailable(Message(exception.Message));
        }
    }

    public async Task<Result<IReadOnlySet<ProviderVideoId>>> FindNotes(CancellationToken cancellationToken)
    {
        var vault = Check();
        if (!vault.IsSuccessful())
        {
            return Result.Unavailable([.. vault.Errors]);
        }

        try
        {
            var found = new HashSet<ProviderVideoId>();
            foreach (var file in Notes())
            {
                var properties = await NoteProperties.Read(file, cancellationToken);
                if (properties.IsSuccessful()
                    && ProviderVideoId.TryParse(properties.Value.Id, out var providerVideoId))
                {
                    found.Add(providerVideoId);
                }
            }

            return found;
        }
        catch (Exception exception) when (IsFileTrouble(exception))
        {
            return Result.Unavailable(Message(exception.Message));
        }
    }

    public async Task<Result<NoteLocation>> CreateNote(
        ProviderVideoId providerVideoId, string address, VideoDetails details, CancellationToken cancellationToken)
    {
        var vault = Check();
        if (!vault.IsSuccessful())
        {
            return Result.Unavailable([.. vault.Errors]);
        }

        // Never made here: a missing Vault folder first has its Videos imported again.
        if (!HasNotesFolder())
        {
            return Result.Unavailable(Message($"its {_settings.Folder}/{NotesFolder} folder is not there yet."));
        }

        var temporary = Path.Combine(NotesPath, TemporaryPrefix + Guid.NewGuid().ToString("N") + TemporarySuffix);
        try
        {
            var taken = Directory.EnumerateFileSystemEntries(NotesPath)
                .Select(entry => Path.GetFileName(entry))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            var file = Path.Combine(
                NotesPath,
                NoteFileName.For(VideoNote.Title(providerVideoId, details), providerVideoId.Value, taken));
            await File.WriteAllTextAsync(
                temporary, VideoNote.Write(providerVideoId, address, details), cancellationToken);
            // Whole or not at all, and over nothing that is there.
            File.Move(temporary, file, overwrite: false);
            return Location(file);
        }
        catch (Exception exception) when (IsFileTrouble(exception))
        {
            return Result.Unavailable(Message(exception.Message));
        }
        finally
        {
            RemoveLeftOver(temporary);
        }
    }

    public async Task<Result> RemoveNote(
        ProviderVideoId providerVideoId, NoteLocation? lastSeen, CancellationToken cancellationToken)
    {
        var note = await FindNote(providerVideoId, lastSeen, cancellationToken);
        if (note.Status == ResultStatus.NotFound)
        {
            return Result.Success();
        }

        if (!note.IsSuccessful())
        {
            return note.ToRefusal();
        }

        try
        {
            File.Delete(FullPath(note.Value));
            return Result.Success();
        }
        catch (DirectoryNotFoundException)
        {
            return Result.Success();
        }
        catch (Exception exception) when (IsFileTrouble(exception))
        {
            return OutOfReach(exception.Message);
        }
    }

    public async Task<Result<string>> ReadTitle(
        ProviderVideoId providerVideoId, NoteLocation location, CancellationToken cancellationToken)
    {
        try
        {
            var properties = await NoteProperties.Read(FullPath(location), cancellationToken);
            return properties.IsSuccessful()
                && properties.Value.Id == providerVideoId.Value
                && properties.Value.Title is { } title
                    ? title
                    : Result.NotFound();
        }
        catch (Exception exception) when (IsFileTrouble(exception))
        {
            return Result.Unavailable(Message(exception.Message));
        }
    }

    private static bool IsFileTrouble(Exception exception) =>
        exception is IOException or UnauthorizedAccessException;

    private static async Task<bool> Carries(
        string file, ProviderVideoId providerVideoId, CancellationToken cancellationToken)
    {
        var properties = await NoteProperties.Read(file, cancellationToken);
        return properties.IsSuccessful() && properties.Value.Id == providerVideoId.Value;
    }

    private static void RemoveLeftOver(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (Exception exception) when (IsFileTrouble(exception))
        {
            // The Vault has just gone; the file is hidden and harmless.
        }
    }

    // The folder itself, wherever a link to it may lead.
    private static string Real(string folder) =>
        new DirectoryInfo(folder).ResolveLinkTarget(returnFinalTarget: true)?.FullName ?? folder;

    // Every note outside the trash and other hidden folders. Links are followed, but each folder is
    // read once, because a link back up the Vault would otherwise be followed for ever.
    private IEnumerable<string> Notes()
    {
        var read = new HashSet<string>(StringComparer.Ordinal);
        var folders = new Stack<string>([Root]);
        while (folders.TryPop(out var folder))
        {
            if (!read.Add(Real(folder)))
            {
                continue;
            }

            foreach (var file in Directory.EnumerateFiles(folder, AnyNote, InOneFolder))
            {
                yield return file;
            }

            foreach (var inner in Directory.EnumerateDirectories(folder, "*", InOneFolder))
            {
                folders.Push(inner);
            }
        }
    }

    // A folder whose name differs only in capitals would be a second folder here and the same one elsewhere.
    private static string? OtherCapitals(string parent, string name) => Directory.EnumerateDirectories(parent)
        .Select(directory => Path.GetFileName(directory))
        .FirstOrDefault(other => other != name && other.Equals(name, StringComparison.OrdinalIgnoreCase));

    private string? FindProblem()
    {
        try
        {
            if (!Directory.Exists(Root))
            {
                return "there is no folder there.";
            }

            if (!Directory.Exists(Path.Combine(Root, ObsidianFolder)))
            {
                return $"it has no {ObsidianFolder} folder, so it is not an Obsidian vault or its drive is "
                    + "not connected.";
            }

            if (OtherCapitals(Root, _settings.Folder) is { } folder)
            {
                return $"it has a folder called {folder}, which differs from {_settings.Folder} only in capitals.";
            }

            if (File.Exists(FolderPath))
            {
                return $"{_settings.Folder} is a file, not a folder.";
            }

            if (File.Exists(NotesPath))
            {
                return $"{_settings.Folder}/{NotesFolder} is a file, not a folder.";
            }

            var deepest = Root;
            if (HasVaultFolder())
            {
                if (OtherCapitals(FolderPath, NotesFolder) is { } notes)
                {
                    return $"{_settings.Folder} has a folder called {notes}, which differs from {NotesFolder} "
                        + "only in capitals.";
                }

                deepest = HasNotesFolder() ? NotesPath : FolderPath;
            }

            ProveItCanBeUsed(deepest);
            if (!HasVaultFolder())
            {
                // Before what went with the folder can be told, every note has to be readable. Finding
                // that out here lets what waits say why.
                ProveEveryNoteCanBeRead();
            }

            return null;
        }
        catch (Exception exception) when (IsFileTrouble(exception))
        {
            return exception.Message;
        }
    }

    private void ProveEveryNoteCanBeRead()
    {
        foreach (var note in Notes())
        {
            try
            {
                File.OpenRead(note).Dispose();
            }
            catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
            {
                // Gone since it was listed, or a link that leads nowhere.
            }
        }
    }

    // Permissions and read-only drives show themselves only when tried.
    private static void ProveItCanBeUsed(string folder)
    {
        _ = Directory.EnumerateFileSystemEntries(folder).Any();
        var probe = Path.Combine(folder, TemporaryPrefix + Guid.NewGuid().ToString("N") + TemporarySuffix);
        using var file = new FileStream(
            probe, FileMode.CreateNew, FileAccess.Write, FileShare.None, 1, FileOptions.DeleteOnClose);
        file.WriteByte(0);
    }

    private string Message(string why) => $"The Vault at {Root} cannot be reached: {why}";

    private Result OutOfReach(string why) => Result.Unavailable(Message(why));

    private string FullPath(NoteLocation location) => Path.Combine(Root, location.Value);

    private NoteLocation Location(string file) =>
        new(Path.GetRelativePath(Root, file).Replace(Path.DirectorySeparatorChar, '/'));
}
