using Videomatic.Application.Videos;

namespace Videomatic.Tests.Infrastructure.Vault;

public sealed class VideoNoteFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    protected override bool RunsJobs => true;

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

            # How Tides Really Work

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
    [InlineData("```js-engine", @"\`\`\`js-engine")]
    [InlineData("~~~dataviewjs", @"\~\~\~dataviewjs")]
    [InlineData("Run `BUTTON[delete]` now", @"Run \`BUTTON\[delete\]\` now")]
    [InlineData("Tides\n```js-engine\nalert(1)\n```", @"Tides \`\`\`js-engine alert(1) \`\`\`")]
    [InlineData("Tides\u2028```\r\n\tmore\u0007", @"Tides \`\`\` more")]
    [InlineData(
        "100%% ==sure== <img src=x> $x$ [[Link]] #tag",
        @"100\%\% \=\=sure\=\= \<img src\=x\> \$x\$ \[\[Link\]\] \#tag")]
    [InlineData(@"Back\slash *and* _under_ | pipe", @"Back\\slash \*and\* \_under\_ \| pipe")]
    [InlineData("Salt &amp; Pepper", @"Salt \&amp; Pepper")]
    public async Task A_title_cannot_form_code_or_anything_else_obsidian_acts_on(string title, string heading)
    {
        YouTube.Answers(new VideoDetails(title, null, null, null));

        var lines = (await WrittenNoteAsync()).Split('\n');

        var body = lines.Skip(1).SkipWhile(line => line != "---").Skip(1);
        Assert.Equal(["", $"# {heading}", "", "## My notes", "", "", "## Transcript", ""], body);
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

    private async Task<string> WrittenNoteAsync()
    {
        using var client = App.CreateClient(AccessToken);
        var response = await client.PostAsJsonAsync("/videos", new { address = "BaOAjmj1Sdk" }, Cancellation);
        response.EnsureSuccessStatusCode();
        // Named after the title, which differs from test to test.
        var notes = Vault.At("Videomatic/Videos");
        await Wait.UntilAsync(() => Directory.Exists(notes) && Directory.EnumerateFiles(notes, "*.md").Any());
        return await File.ReadAllTextAsync(Assert.Single(Directory.GetFiles(notes, "*.md")), Cancellation);
    }
}
