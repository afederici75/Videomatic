using System.Globalization;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace Videomatic.Infrastructure.Vault;

/// <summary>
/// What the app reads back from a note's properties. Obsidian rewrites them in its own style when the person edits
/// them, so they are read as YAML, and each value as text.
/// </summary>
internal sealed record NoteProperties
{
    [YamlMember(Alias = VideoNote.IdProperty, ApplyNamingConventions = false)]
    public string? Id { get; init; }

    public string? Title { get; init; }

    public string? Channel { get; init; }

    public string? Uploaded { get; init; }

    public string? Duration { get; init; }

    /// <summary>The properties of a note, or none for a text that has none that can be read.</summary>
    public static NoteProperties Read(string note)
    {
        // Only a note that starts with properties has them, and only once they are closed, as Obsidian reads it.
        var lines = note.ReplaceLineEndings("\n").Split('\n');
        if (lines[0] != VideoNote.Fence || Array.IndexOf(lines, VideoNote.Fence, 1) < 0)
        {
            return None;
        }

        try
        {
            using var reader = new StringReader(note);
            var parser = new Parser(reader);
            parser.Consume<StreamStart>();
            parser.Consume<DocumentStart>();
            // Stops where the properties close, so whatever the note says after them does not matter.
            return Deserializer.Deserialize<NoteProperties>(parser) ?? None;
        }
        catch (YamlException)
        {
            return None;
        }
    }

    /// <summary>The details these properties give, or null without a title.</summary>
    public VideoDetails? ToDetails() => string.IsNullOrWhiteSpace(Title)
        ? null
        : new VideoDetails(Title, Channel, Date(Uploaded), Length(Duration));

    private static readonly NoteProperties None = new();

    private static readonly IDeserializer Deserializer = new DeserializerBuilder()
        .WithNamingConvention(CamelCaseNamingConvention.Instance)
        .IgnoreUnmatchedProperties()
        .Build();

    private static DateOnly? Date(string? text) =>
        DateOnly.TryParseExact(text, VideoNote.DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : null;

    // Minutes and seconds, or hours, minutes and seconds, as the note's writer puts them.
    private static TimeSpan? Length(string? text)
    {
        var parts = text?.Split(':') ?? [];
        if (parts.Length is not (2 or 3))
        {
            return null;
        }

        var seconds = 0;
        foreach (var part in parts)
        {
            if (!int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var number))
            {
                return null;
            }

            seconds = (seconds * 60) + number;
        }

        return TimeSpan.FromSeconds(seconds);
    }
}
