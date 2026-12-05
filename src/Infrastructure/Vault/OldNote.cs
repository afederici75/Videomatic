namespace Videomatic.Infrastructure.Vault;

/// <summary>
/// An older note of a video, set aside before a new one is written: its ID is marked old, so that the app
/// no longer takes it for the Video's note. Everything else in it stays as it was.
/// </summary>
internal static class OldNote
{
    /// <summary>The note with its ID marked old, or null when it is not a note of that video.</summary>
    /// <param name="note">A note's text, whoever wrote it.</param>
    public static string? SetAside(string note, ProviderVideoId providerVideoId)
    {
        var lines = note.Split('\n');
        if (lines[0] != VideoNote.Fence)
        {
            return null;
        }

        for (var index = 1; index < lines.Length; index++)
        {
            var line = lines[index];
            if (line == VideoNote.Fence)
            {
                return null;
            }

            if (!line.StartsWith(IdPrefix, StringComparison.Ordinal))
            {
                continue;
            }

            if (Unquoted(line[IdPrefix.Length..].Trim()) != providerVideoId.Value)
            {
                return null;
            }

            // Only a note whose properties end is one, as Obsidian reads it.
            if (!lines.Skip(index + 1).Contains(VideoNote.Fence))
            {
                return null;
            }

            lines[index] = $"{IdPrefix} {NoteText.Quote(OldPrefix + providerVideoId.Value)}";
            return string.Join('\n', lines);
        }

        return null;
    }

    private const string IdPrefix = VideoNote.IdProperty + ":";
    private const string OldPrefix = "old-";
    private static readonly char[] Quotes = ['"', '\''];

    // As Obsidian may write the ID with either quotes or none.
    private static string Unquoted(string value) =>
        value.Length >= 2 && Quotes.Contains(value[0]) && value[^1] == value[0] ? value[1..^1] : value;
}
