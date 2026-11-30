using System.Buffers;

namespace Videomatic.Infrastructure.Vault;

/// <summary>What the settings must say, and what must be on disk, for the app to start. It writes nothing.</summary>
internal sealed class VaultOptionsValidator : AbstractValidator<VaultOptions>
{
    public VaultOptionsValidator()
    {
        // The first thing wrong is the one to say, as what follows depends on it.
        ClassLevelCascadeMode = CascadeMode.Stop;
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(vault => vault.Path)
            .NotEmpty()
            .WithMessage($"No Vault is configured. Set {VaultOptions.PathKey} to the full path of your Obsidian "
                + "vault, in appsettings.json or in the environment variable Vault__Path.")
            .Must(Path.IsPathFullyQualified)
            .WithMessage(vault => $"{VaultOptions.PathKey} must be a full path, and {vault.Path} is not.");

        RuleFor(vault => vault.Folder)
            .Must(IsOneVisibleName)
            .WithMessage(vault =>
                $"{VaultOptions.FolderKey} must be the name of one folder in the Vault, not starting with a dot, "
                + $"and \"{vault.Folder}\" is not.");

        RuleFor(vault => vault).Custom(CheckWhatIsThere);
    }

    private const string ObsidianFolder = ".obsidian";
    private const char HiddenPrefix = '.';

    private static readonly SearchValues<char> Separators = SearchValues.Create('/', '\\');

    // A dot first would hide the folder from Obsidian, or name the Vault itself or what holds it.
    private static bool IsOneVisibleName(string folder) =>
        !string.IsNullOrWhiteSpace(folder)
        && !folder.AsSpan().ContainsAny(Separators)
        && !folder.StartsWith(HiddenPrefix);

    private static void CheckWhatIsThere(VaultOptions vault, ValidationContext<VaultOptions> context)
    {
        try
        {
            if (!HoldsObsidianFolder(vault.Path))
            {
                context.AddFailure(
                    $"{vault.Path} is not an Obsidian vault, as it has no {ObsidianFolder} folder. Set "
                    + $"{VaultOptions.PathKey} to the root of your vault.");
                return;
            }

            RefuseOtherCapitals(vault.Path, vault.Folder, context);
            RefuseOtherCapitals(vault.FolderPath, VaultOptions.NotesFolder, context);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            context.AddFailure($"The Vault at {vault.Path} cannot be read: {exception.Message}");
        }
    }

    // Unlike Directory.Exists, which answers no to both, this tells a folder that is not there from one that
    // may not be looked at, which is thrown.
    private static bool HoldsObsidianFolder(string path)
    {
        try
        {
            return File.GetAttributes(Path.Combine(path, ObsidianFolder)).HasFlag(FileAttributes.Directory);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return false;
        }
    }

    // Systems that ignore capitals, which a synced Vault may reach, would take the two names for one.
    private static void RefuseOtherCapitals(string parent, string own, ValidationContext<VaultOptions> context)
    {
        if (!Directory.Exists(parent))
        {
            return;
        }

        var found = Directory.EnumerateDirectories(parent)
            .Select(Path.GetFileName)
            .FirstOrDefault(name => name != own && string.Equals(name, own, StringComparison.OrdinalIgnoreCase));
        if (found is not null)
        {
            context.AddFailure($"The folder {found} in the Vault differs from {own} only in capitals. Rename it.");
        }
    }
}
