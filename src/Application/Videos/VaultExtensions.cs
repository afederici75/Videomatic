namespace Videomatic.Application.Videos;

internal static class VaultExtensions
{
    /// <summary>The title in a Video's note, or nothing while there is none to read.</summary>
    public static async Task<string?> TitleOf(this IVault vault, Video video, CancellationToken cancellationToken)
    {
        if (video.NoteLocation is null)
        {
            return null;
        }

        var title = await vault.ReadTitle(video.ProviderVideoId, video.NoteLocation, cancellationToken);
        return title.IsSuccessful() ? title.Value : null;
    }
}
