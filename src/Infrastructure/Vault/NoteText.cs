using System.Buffers;
using System.Globalization;
using System.Text;

namespace Videomatic.Infrastructure.Vault;

/// <summary>
/// Makes text from outside safe to put in a note, where it must not be able to form code blocks or
/// anything else that Obsidian or its plugins act on.
/// </summary>
internal static class NoteText
{
    /// <summary>The text on one line, with nothing in it that is not printed.</summary>
    public static string OneLine(string text)
    {
        var line = new StringBuilder();
        var space = false;
        foreach (var rune in text.EnumerateRunes())
        {
            var category = Rune.GetUnicodeCategory(rune);
            if (Rune.IsWhiteSpace(rune) || category == UnicodeCategory.Control)
            {
                space = line.Length > 0;
                continue;
            }

            // Characters that stand for nothing, which YAML does not take.
            if (category == UnicodeCategory.OtherNotAssigned)
            {
                continue;
            }

            if (space)
            {
                line.Append(' ');
                space = false;
            }

            line.Append(rune.ToString());
        }

        return line.ToString();
    }

    /// <summary>One line of text as markdown that shows exactly that text.</summary>
    public static string Escape(string line)
    {
        var escaped = new StringBuilder();
        foreach (var character in line)
        {
            if (Markdown.Contains(character))
            {
                escaped.Append(EscapePrefix);
            }

            escaped.Append(character);
        }

        return escaped.ToString();
    }

    /// <summary>One line of text as a quoted YAML string, so that digits or a colon are still text.</summary>
    public static string Quote(string line) =>
        $"\"{line.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal)}\"";

    private const char EscapePrefix = '\\';

    // What begins code, links, HTML and its entities, comments, maths, tags, highlights or emphasis.
    private static readonly SearchValues<char> Markdown = SearchValues.Create("\\`*_[]<>&#%$=|~");
}
