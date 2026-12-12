namespace Videomatic.Infrastructure.Vault;

/// <summary>Where the Vault is, and the name of the one folder in it that the app writes into.</summary>
internal sealed class VaultOptions
{
    /// <summary>The part of the settings these come from.</summary>
    public const string SectionName = "Vault";

    /// <summary>The setting for <see cref="Path"/>, as the person finds it.</summary>
    public const string PathKey = $"{SectionName}:{nameof(Path)}";

    /// <summary>The setting for <see cref="Folder"/>, as the person finds it.</summary>
    public const string FolderKey = $"{SectionName}:{nameof(Folder)}";

    /// <summary>The folder for the Video notes, inside <see cref="Folder"/>.</summary>
    public const string NotesFolder = "Videos";

    /// <summary>The folder whose presence makes a folder a Vault, so that an unmounted one is not taken for empty.</summary>
    public const string ObsidianFolder = ".obsidian";

    /// <summary>The Vault's root. Empty by default, as the app cannot guess it.</summary>
    public string Path { get; init; } = string.Empty;

    public string Folder { get; init; } = "Videomatic";

    /// <summary>The full path of the app's folder.</summary>
    public string FolderPath => System.IO.Path.Combine(Path, Folder);

    /// <summary>The full path of the folder for the Video notes.</summary>
    public string NotesPath => System.IO.Path.Combine(FolderPath, NotesFolder);

    /// <summary>Where a file of that name in the folder for the Video notes is, from the Vault's root.</summary>
    public NoteLocation LocationOfNote(string fileName) => new($"{Folder}/{NotesFolder}/{fileName}");

    /// <summary>The full path of a note, from where it is in the Vault.</summary>
    public string PathOf(NoteLocation noteLocation) => System.IO.Path.Combine(Path, noteLocation.Value);
}
