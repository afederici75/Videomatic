using Microsoft.Extensions.Configuration;

namespace Videomatic.Infrastructure.Vault;

/// <summary>Where the Vault is, and the name of the one folder in it that the app writes into.</summary>
internal sealed record VaultSettings(string Path, string Folder)
{
    public const string PathKey = "Vault:Path";
    public const string FolderKey = "Vault:Folder";
    public const string DefaultFolder = "Videomatic";

    private const char Hidden = '.';

    public static VaultSettings Read(IConfiguration configuration) => new(
        configuration[PathKey]?.Trim() ?? string.Empty,
        configuration[FolderKey] is { } folder && !string.IsNullOrWhiteSpace(folder) ? folder.Trim() : DefaultFolder);

    /// <summary>What is wrong with the settings themselves, or nothing.</summary>
    public string? Problem()
    {
        if (Path.Length == 0)
        {
            return $"No Vault is configured. Set {PathKey} to the full path of your Obsidian vault, in the "
                + "settings file or in the environment variable Vault__Path.";
        }

        if (!System.IO.Path.IsPathFullyQualified(Path))
        {
            return $"{PathKey} must be a full path, not {Path}.";
        }

        var oneName = Folder.IndexOfAny(['/', '\\']) < 0 && !Folder.StartsWith(Hidden);
        return oneName ? null : $"{FolderKey} must be the name of one folder in the Vault, not {Folder}.";
    }
}
