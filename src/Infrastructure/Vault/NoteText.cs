using System.Globalization;
using System.Text;

namespace Videomatic.Infrastructure.Vault;

/// <summary>
/// Makes text from outside safe to put in a note, where it must not be able to form code blocks or
/// anything else that Obsidian or its plugins act on.
/// </summary>
internal static class NoteText
{
    // What begins code, links, HTML, comments, maths, tags, highlights or emphasis.
    private const string Markdown = "\\`*_[]<>#%$=|~";

    /// <summary>The text on one line, with nothing in it that is not printed.</summary>
    public static string OneLine(string? text)
    {
        var line = new StringBuilder();
        var space = false;
        foreach (var rune in (text ?? string.Empty).EnumerateRunes())
        {
            var category = Rune.GetUnicodeCategory(rune);
            if (Rune.IsWhiteSpace(rune) || category == UnicodeCategory.Control)
            {
                space = line.Length > 0;
                continue;
            }

            if (category is UnicodeCategory.Surrogate or UnicodeCategory.OtherNotAssigned)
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
                escaped.Append('\\');
            }

            escaped.Append(character);
        }

        return escaped.ToString();
    }

    /// <summary>One line of text as a quoted YAML string.</summary>
    public static string Quote(string line) =>
        $"\"{line.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal)}\"";
}
