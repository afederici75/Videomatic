namespace Videomatic.Infrastructure.Vault;

/// <summary>A file the app keeps in the Vault only while it works.</summary>
internal static class TemporaryFile
{
    /// <summary>A new name in the folder. It starts with a dot, which hides the file from Obsidian.</summary>
    public static string NewPathIn(string folder) => Path.Combine(folder, $"{Prefix}{Guid.NewGuid():N}{Suffix}");

    private const string Prefix = ".videomatic-";
    private const string Suffix = ".tmp";
}
