using Microsoft.Extensions.DependencyInjection;
using Videomatic.Application.Videos;
using Videomatic.Application.Videos.Queries;
using Videomatic.Application.Videos.Services;
using Videomatic.Domain.Videos;
using Videomatic.SharedKernel.CQRS;

namespace Videomatic.Tests.Infrastructure.Vault;

public sealed class VideoNoteFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    [Fact]
    public async Task What_youtube_does_not_say_is_left_out()
    {
        YouTube.Answers(new VideoDetails("How Tides Really Work", channel: "  ", uploaded: null, duration: null));

        var note = await WrittenNoteAsync();

        Assert.Equal(
            """
            ---
            videomatic_id: "BaOAjmj1Sdk"
            title: "How Tides Really Work"
            url: "https://www.youtube.com/watch?v=BaOAjmj1Sdk"
            tags:
              - youtube
            ---

            ## My notes


            ## Transcript

            """,
            note);
    }

    [Theory]
    [InlineData(59, "0:59")]
    [InlineData(724, "12:04")]
    [InlineData(3600, "1:00:00")]
    [InlineData(36_125, "10:02:05")]
    public async Task The_duration_is_written_as_a_clock_shows_it(int seconds, string written)
    {
        YouTube.Answers(new VideoDetails("Tides", null, null, TimeSpan.FromSeconds(seconds)));

        var note = await WrittenNoteAsync();

        Assert.Contains($"\nduration: \"{written}\"\n", note);
    }

    [Theory]
    [InlineData("```js-engine")]
    [InlineData("~~~dataviewjs")]
    [InlineData("Run `BUTTON[delete]` now")]
    [InlineData("Tides\n```js-engine\nalert(1)\n```")]
    [InlineData("Tides\u2028```\r\n\tmore\u0007")]
    [InlineData("100%% ==sure== <img src=x> $x$ [[Link]] #tag")]
    public async Task A_title_cannot_form_code_or_anything_else_obsidian_acts_on(string title)
    {
        YouTube.Answers(new VideoDetails(title, null, null, null));

        var lines = (await WrittenNoteAsync()).Split('\n');

        // Only among the properties, as one quoted line.
        var body = lines.Skip(1).SkipWhile(line => line != "---").Skip(1);
        Assert.Equal(["", "## My notes", "", "", "## Transcript", ""], body);
        Assert.DoesNotContain(lines, line => line.TrimStart().StartsWith("```", StringComparison.Ordinal)
            || line.TrimStart().StartsWith("~~~", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_title_and_channel_are_each_one_quoted_line_among_the_properties()
    {
        YouTube.Answers(new VideoDetails(
            "He said \"no\" \\ yes:\n---\ntags: [evil]", "The \"Kitchen\"\r\nTable", null, null));

        var note = await WrittenNoteAsync();

        Assert.Contains("\ntitle: \"He said \\\"no\\\" \\\\ yes: --- tags: [evil]\"\n", note);
        Assert.Contains("\nchannel: \"The \\\"Kitchen\\\" Table\"\n", note);
    }

    [Theory]
    [InlineData("videomatic_id: BaOAjmj1Sdk\ntitle: How Tides Really Work")]
    [InlineData("title: 'How Tides Really Work'\nvideomatic_id: BaOAjmj1Sdk\nrating: 5")]
    public async Task A_title_is_read_however_obsidian_has_rewritten_the_properties(string properties)
    {
        await File.WriteAllTextAsync(await AddedNoteAsync(), $"---\n{properties}\n---\n", Cancellation);

        Assert.Equal("How Tides Really Work", await ListedTitleAsync());
    }

    [Theory]
    [InlineData("Just text, with no properties.")]
    [InlineData("---\nvideomatic_id: -aOAjmj1S_k\ntitle: Another video's\n---\n")]
    [InlineData("---\nvideomatic_id: BaOAjmj1Sdk\ntitle: [unfinished\n---\n")]
    public async Task A_note_that_is_not_readably_this_videos_gives_no_title(string note)
    {
        await File.WriteAllTextAsync(await AddedNoteAsync(), note, Cancellation);

        Assert.Null(await ListedTitleAsync());
    }

    [Fact]
    public async Task The_details_of_many_videos_are_read_in_one_call()
    {
        YouTube.Answers(new VideoDetails("Tides", "Kitchen Table", new DateOnly(2024, 1, 2), TimeSpan.FromSeconds(724)));
        await AddWithNoteAsync("BaOAjmj1Sdk");
        YouTube.Answers(new VideoDetails("Waves", null, null, TimeSpan.FromSeconds(36_125)));
        await AddWithNoteAsync("-aOAjmj1S_k");

        var read = await ReadDetailsAsync();

        Assert.Equal(
            [
                new VideoDetails("Tides", "Kitchen Table", new DateOnly(2024, 1, 2), TimeSpan.FromSeconds(724)),
                new VideoDetails("Waves", null, null, TimeSpan.FromSeconds(36_125)),
            ],
            read);
    }

    [Theory]
    [InlineData("uploaded: 2024-01-02\nduration: 12:04\ntags: youtube\naliases:\n  - Tides")]
    [InlineData("uploaded: '2024-01-02'\nduration: '12:04'")]
    public async Task Details_are_read_however_obsidian_has_rewritten_the_properties(string properties)
    {
        await File.WriteAllTextAsync(
            await AddedNoteAsync(), $"---\nvideomatic_id: BaOAjmj1Sdk\ntitle: Tides\n{properties}\n---\n", Cancellation);

        var details = Assert.Single(await ReadDetailsAsync());

        Assert.Equal(new VideoDetails("Tides", null, new DateOnly(2024, 1, 2), TimeSpan.FromSeconds(724)), details);
    }

    [Fact]
    public async Task A_date_or_duration_that_cannot_be_read_is_left_out()
    {
        await File.WriteAllTextAsync(
            await AddedNoteAsync(),
            "---\nvideomatic_id: BaOAjmj1Sdk\ntitle: Tides\nuploaded: last week\nduration: long\n---\n",
            Cancellation);

        var details = Assert.Single(await ReadDetailsAsync());

        Assert.Equal(new VideoDetails("Tides", null, null, null), details);
    }

    // In the order the Videos were added.
    private async Task<IReadOnlyList<VideoDetails>> ReadDetailsAsync()
    {
        await using var scope = App.Services.CreateAsyncScope();
        var videos = await scope.ServiceProvider.GetRequiredService<IReadRepository<Video>>().ListAsync(Cancellation);
        var locations = videos.OrderBy(video => video.Id.Value).Select(video => video.NoteLocation!).ToList();
        var notes = await App.Services.GetRequiredService<IVault>().ReadNotesAsync(locations, Cancellation);
        return [.. locations.Where(notes.ContainsKey).Select(location => notes[location].Details)];
    }

    private async Task<string> AddedNoteAsync() => Vault.At((await AddWithNoteAsync("BaOAjmj1Sdk")).Value);

    private async Task<string?> ListedTitleAsync()
    {
        using var client = App.CreateClient(AccessToken);
        var listed = await client.GetFromJsonAsync<ListVideosQuery.Item[]>("/videos", Json.Options, Cancellation);
        return Assert.Single(listed!).Title;
    }

    private async Task<string> WrittenNoteAsync()
    {
        await WriteNoteAsync("BaOAjmj1Sdk");
        // Named after the title, which differs from test to test.
        var notes = Vault.At("Videomatic/Videos");
        return await File.ReadAllTextAsync(Assert.Single(Directory.GetFiles(notes, "*.md")), Cancellation);
    }
}
