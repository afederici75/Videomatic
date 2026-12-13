namespace Videomatic.Infrastructure.Vault;

/// <summary>
/// An older Video note, set aside before a new one is written: its ID is marked old, so that the app no
/// longer takes it for the Video's note. Everything else in it stays as it was.
/// </summary>
internal static class OldNote
{
    /// <summary>The note with its ID marked old, or null when it is not a Video note of that video.</summary>
    /// <param name="note">A note's text, whoever wrote it.</param>
    public static string? SetAside(string note, ProviderVideoId providerVideoId)
    {
        if (NoteProperties.Read(note).Id != providerVideoId.Value)
        {
            return null;
        }

        var lines = note.Split('\n');
        var index = Array.FindIndex(lines, line => line.StartsWith(IdPrefix, StringComparison.Ordinal));
        // The ID can be written in ways that YAML reads and this cannot change.
        if (index < 0)
        {
            return null;
        }

        lines[index] = $"{IdPrefix} {NoteText.Quote(OldPrefix + providerVideoId.Value)}";
        return string.Join('\n', lines);
    }

    private const string IdPrefix = VideoNote.IdProperty + ":";
    private const string OldPrefix = "old-";
}
