namespace Videomatic.Application.Videos;

internal static class VaultExtensions
{
    /// <summary>The titles in the Videos' notes, each read from where the note was last seen.</summary>
    /// <returns>The titles by Video, leaving out one whose own note is not there to read.</returns>
    public static async Task<IReadOnlyDictionary<VideoId, string>> ReadTitlesAsync(
        this IVault vault, IReadOnlyCollection<Video> videos, CancellationToken cancellationToken)
    {
        var notes = await vault.ReadNotesAsync(videos.Select(video => video.NoteLocation).OfType<NoteLocation>(),
            cancellationToken);
        var titles = new Dictionary<VideoId, string>();
        foreach (var video in videos)
        {
            // Another video's note may be there by now, as the person renames notes.
            if (video.NoteLocation is { } location
                && notes.TryGetValue(location, out var note)
                && note.ProviderVideoId == video.ProviderVideoId.Value)
            {
                titles.Add(video.Id, note.Details.Title);
            }
        }

        return titles;
    }
}
