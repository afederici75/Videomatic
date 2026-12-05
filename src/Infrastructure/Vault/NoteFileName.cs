using System.Text;

namespace Videomatic.Infrastructure.Vault;

/// <summary>
/// A file name for a note, made from its title: one that every device the Vault may be synced to
/// accepts, that Obsidian can link to, and that no other file there has.
/// </summary>
internal static class NoteFileName
{
    /// <summary>What every Video note's name ends with, so that Obsidian takes the file for a note.</summary>
    public const string Extension = ".md";

    // Refused by some file system, or taking part in Obsidian's links.
    private const string NotAllowed = "\\/:*?\"<>|#^[]";

    // Leaves room for a number and the extension well within what file systems and sync services take.
    private const int MostBytes = 150;

    private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    /// <param name="title">The title as the Provider gives it.</param>
    /// <param name="fallback">The name for a title with nothing usable in it.</param>
    /// <param name="taken">The names in use, compared without regard to capitals.</param>
    public static string For(string title, string fallback, IReadOnlySet<string> taken)
    {
        var usable = new string([.. title.Select(character => NotAllowed.Contains(character) ? ' ' : character)]);
        var name = Trim(Shorten(Trim(NoteText.OneLine(usable))));
        if (name.Length == 0)
        {
            name = fallback;
        }

        // A reserved name stays reserved whatever extension follows it.
        if (Reserved.Contains(name.Split('.')[0].TrimEnd()))
        {
            name = $"{fallback} {name}";
        }

        return Unique(name, taken);
    }

    /// <summary>The name for an older note, once set aside: its own, marked old.</summary>
    /// <param name="fileName">The older note's name, which is already safe.</param>
    /// <param name="taken">The names in use, compared without regard to capitals.</param>
    public static string ForOld(string fileName, IReadOnlySet<string> taken) =>
        Unique($"{Path.GetFileNameWithoutExtension(fileName)}{OldMark}", taken);

    private const string OldMark = " (old)";

    private static string Unique(string name, IReadOnlySet<string> taken)
    {
        var file = name + Extension;
        for (var number = 2; taken.Contains(file); number++)
        {
            file = $"{name} {number}{Extension}";
        }

        return file;
    }

    // A leading dot would hide the file; a trailing one is dropped by some file systems.
    private static string Trim(string name) => name.Trim(' ', '.');

    private static string Shorten(string name)
    {
        var shortened = new StringBuilder();
        var bytes = 0;
        foreach (var rune in name.EnumerateRunes())
        {
            bytes += rune.Utf8SequenceLength;
            if (bytes > MostBytes)
            {
                break;
            }

            shortened.Append(rune.ToString());
        }

        return shortened.ToString();
    }
}
