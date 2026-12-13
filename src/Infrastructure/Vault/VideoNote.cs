using System.Globalization;
using System.Text;

namespace Videomatic.Infrastructure.Vault;

/// <summary>What a new Video note says.</summary>
internal static class VideoNote
{
    /// <summary>The property that says which video a Video note is of.</summary>
    public const string IdProperty = "videomatic_id";

    /// <summary>The property that holds the title, which the app reads back.</summary>
    public const string TitleProperty = "title";

    /// <summary>The line before and after the properties.</summary>
    public const string Fence = "---";

    /// <summary>How the upload date is written.</summary>
    public const string DateFormat = "yyyy-MM-dd";

    public static string Write(ProviderVideoId providerVideoId, VideoDetails details)
    {
        var title = NoteText.OneLine(details.Title);
        var note = new StringBuilder();
        Line(note, Fence);
        Line(note, $"{IdProperty}: {NoteText.Quote(providerVideoId.Value)}");
        Line(note, $"{TitleProperty}: {NoteText.Quote(title)}");
        Line(note, $"{AddressProperty}: {NoteText.Quote(providerVideoId.ToAddress())}");
        if (details.Channel is { } channel)
        {
            Line(note, $"{ChannelProperty}: {NoteText.Quote(NoteText.OneLine(channel))}");
        }

        if (details.Uploaded is { } uploaded)
        {
            Line(note, $"{UploadedProperty}: {uploaded.ToString(DateFormat, CultureInfo.InvariantCulture)}");
        }

        if (details.Duration is { } duration)
        {
            Line(note, $"{DurationProperty}: {NoteText.Quote(DurationText(duration))}");
        }

        Line(note, $"{TagsProperty}:");
        Line(note, $"  - {Tag}");
        Line(note, Fence);
        Line(note, string.Empty);
        Line(note, OwnNotesHeading);
        Line(note, string.Empty);
        Line(note, string.Empty);
        Line(note, TranscriptHeading);
        return note.ToString();
    }

    private const string AddressProperty = "url";
    private const string ChannelProperty = "channel";
    private const string UploadedProperty = "uploaded";
    private const string DurationProperty = "duration";
    private const string TagsProperty = "tags";
    private const string OwnNotesHeading = "## My notes";
    private const string TranscriptHeading = "## Transcript";
    private const string Tag = "youtube";

    private static string DurationText(TimeSpan duration) => duration.TotalHours >= 1
        ? string.Create(CultureInfo.InvariantCulture, $"{(int)duration.TotalHours}:{duration:mm\\:ss}")
        : string.Create(CultureInfo.InvariantCulture, $"{(int)duration.TotalMinutes}:{duration:ss}");

    // The same line ending on every computer the Vault is synced to.
    private static void Line(StringBuilder note, string line) => note.Append(line).Append('\n');
}
