using Microsoft.Extensions.DependencyInjection;
using Videomatic.Application.Videos;
using Videomatic.Application.Videos.Services;
using Videomatic.Domain.Videos.ValueObjects;

namespace Videomatic.Tests.Infrastructure.Vault;

public sealed class NoteFileNameFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    private const string Notes = "Videomatic/Videos";

    private readonly StoppedClock _clock = new();

    [Theory]
    [InlineData("How Tides Really Work", "How Tides Really Work")]
    [InlineData("AC/DC: Live? <Yes> \"No\" | * \\", "AC DC Live Yes No")]
    [InlineData("Part #1 [of 2] ^top", "Part 1 of 2 top")]
    [InlineData("Tides\n\tand\u2028waves\u0007", "Tides and waves")]
    [InlineData("...hidden and trailing...", "hidden and trailing")]
    [InlineData("Mareas y olas \U0001F30A", "Mareas y olas \U0001F30A")]
    [InlineData("CON", "BaOAjmj1Sdk CON")]
    [InlineData("nul.txt", "BaOAjmj1Sdk nul.txt")]
    [InlineData("???", "BaOAjmj1Sdk")]
    public async Task A_title_is_made_safe_as_a_file_name(string title, string name)
    {
        YouTube.Answers(new VideoDetails(title, null, null, null));

        await WriteNoteAsync("BaOAjmj1Sdk");

        Assert.Equal([$"{name}.md"], Names());
    }

    [Fact]
    public async Task A_very_long_title_is_cut_between_characters()
    {
        YouTube.Answers(new VideoDetails(string.Concat(Enumerable.Repeat("\U0001F30A", 100)), null, null, null));

        await WriteNoteAsync("BaOAjmj1Sdk");

        // 150 bytes at most, and each of these takes four.
        Assert.Equal([string.Concat(Enumerable.Repeat("\U0001F30A", 37)) + ".md"], Names());
    }

    [Fact]
    public async Task Videos_with_one_title_get_notes_of_their_own_and_no_file_is_written_over()
    {
        Directory.CreateDirectory(Vault.At(Notes));
        await File.WriteAllTextAsync(Vault.At($"{Notes}/tides.md"), "Mine", Cancellation);
        YouTube.Answers(new VideoDetails("Tides", null, null, null));

        await WriteNoteAsync("BaOAjmj1Sdk");
        await WriteNoteAsync("dQw4w9WgXcQ");

        Assert.Equal(["Tides 2.md", "Tides 3.md", "tides.md"], Names());
        Assert.Equal("Mine", await File.ReadAllTextAsync(Vault.At($"{Notes}/tides.md"), Cancellation));
    }

    [Fact]
    public async Task An_older_note_of_the_same_video_is_left_as_it_was()
    {
        const string Older = "---\nvideomatic_id: BaOAjmj1Sdk\n---\nMy own words.\n";
        Directory.CreateDirectory(Vault.At(Notes));
        await File.WriteAllTextAsync(Vault.At($"{Notes}/Tides.md"), Older, Cancellation);
        YouTube.Answers(new VideoDetails("Tides", null, null, null));

        await WriteNoteAsync("BaOAjmj1Sdk");

        Assert.Equal(["Tides 2.md", "Tides.md"], Names());
        Assert.Equal(Older, await File.ReadAllTextAsync(Vault.At($"{Notes}/Tides.md"), Cancellation));
    }

    protected override void Register(IServiceCollection services) => services.AddSingleton<TimeProvider>(_clock);

    private List<string> Names() => Directory.Exists(Vault.At(Notes))
        ? [.. Directory.EnumerateFiles(Vault.At(Notes), "*.md").Select(file => Path.GetFileName(file)).Order(StringComparer.Ordinal)]
        : [];
}
