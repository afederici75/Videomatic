using System.Globalization;
using System.Text;

namespace Videomatic.Infrastructure.Vault;

/// <summary>What a new Video note says.</summary>
internal static class VideoNote
{
    public const string IdProperty = "videomatic_id";
    public const string TitleProperty = "title";

    private const string AddressProperty = "url";
    private const string ChannelProperty = "channel";
    private const string UploadedProperty = "uploaded";
    private const string DurationProperty = "duration";
    private const string TagsProperty = "tags";
    private const string OwnNotesHeading = "## My notes";
    private const string TranscriptHeading = "## Transcript";
    private const string Fence = "---";
    private const string Tag = "youtube";
    private const string DateFormat = "yyyy-MM-dd";

    public static string Write(ProviderVideoId providerVideoId, string address, VideoDetails details)
    {
        var title = Title(providerVideoId, details);
        var note = new StringBuilder();
        Line(note, Fence);
        Line(note, $"{IdProperty}: {NoteText.Quote(providerVideoId.Value)}");
        Line(note, $"{TitleProperty}: {NoteText.Quote(title)}");
        Line(note, $"{AddressProperty}: {NoteText.Quote(address)}");
        if (NoteText.OneLine(details.Channel) is { Length: > 0 } channel)
        {
            Line(note, $"{ChannelProperty}: {NoteText.Quote(channel)}");
        }

        if (details.Uploaded is { } uploaded)
        {
            Line(note, $"{UploadedProperty}: {uploaded.ToString(DateFormat, CultureInfo.InvariantCulture)}");
        }

        if (details.Duration is { } duration)
        {
            Line(note, $"{DurationProperty}: {NoteText.Quote(Length(duration))}");
        }

        Line(note, $"{TagsProperty}:");
        Line(note, $"  - {Tag}");
        Line(note, Fence);
        Line(note, string.Empty);
        Line(note, $"# {NoteText.Escape(title)}");
        Line(note, string.Empty);
        Line(note, OwnNotesHeading);
        Line(note, string.Empty);
        Line(note, string.Empty);
        Line(note, TranscriptHeading);
        return note.ToString();
    }

    /// <summary>The title as one line, or the video's ID for one without a title.</summary>
    public static string Title(ProviderVideoId providerVideoId, VideoDetails details) =>
        NoteText.OneLine(details.Title) is { Length: > 0 } title ? title : providerVideoId.Value;

    private static string Length(TimeSpan duration) => duration.TotalHours >= 1
        ? string.Create(CultureInfo.InvariantCulture, $"{(int)duration.TotalHours}:{duration:mm\\:ss}")
        : string.Create(CultureInfo.InvariantCulture, $"{(int)duration.TotalMinutes}:{duration:ss}");

    // The same line ending on every computer the Vault is synced to.
    private static void Line(StringBuilder note, string line) => note.Append(line).Append('\n');
}
