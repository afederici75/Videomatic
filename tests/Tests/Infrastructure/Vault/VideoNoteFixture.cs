using Videomatic.Application.Videos;

namespace Videomatic.Tests.Infrastructure.Vault;

public sealed class VideoNoteFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    [Fact]
    public async Task A_submitted_video_gets_a_note_named_after_its_title()
    {
        YouTube.Answers(new VideoDetails(
            "How Tides Really Work", "Kitchen Table Science", new DateOnly(2026, 10, 14), TimeSpan.FromSeconds(724)));
        using var client = App.CreateClient(AccessToken);

        await client.PostAsJsonAsync("/videos", new { address = "https://youtu.be/BaOAjmj1Sdk" }, Cancellation);

        var note = await Vault.WaitForNote("Videomatic/Videos/How Tides Really Work.md");
        Assert.Equal(
            """
            ---
            videomatic_id: "BaOAjmj1Sdk"
            title: "How Tides Really Work"
            url: "https://www.youtube.com/watch?v=BaOAjmj1Sdk"
            channel: "Kitchen Table Science"
            uploaded: 2026-10-14
            duration: "12:04"
            tags:
              - youtube
            ---

            # How Tides Really Work

            ## My notes


            ## Transcript

            """,
            note);
    }

    [Fact]
    public async Task What_the_provider_does_not_say_is_left_out()
    {
        YouTube.Answers(new VideoDetails("", null, null, null));

        var video = await Library.Submit("BaOAjmj1Sdk");

        var note = await Vault.WaitForNote("Videomatic/Videos/BaOAjmj1Sdk.md");
        Assert.Equal(
            """
            ---
            videomatic_id: "BaOAjmj1Sdk"
            title: "BaOAjmj1Sdk"
            url: "https://www.youtube.com/watch?v=BaOAjmj1Sdk"
            tags:
              - youtube
            ---

            # BaOAjmj1Sdk

            ## My notes


            ## Transcript

            """,
            note);
        Assert.Equal("BaOAjmj1Sdk", (await Library.WaitForNote(video)).Title);
    }

    [Theory]
    [InlineData(59, "0:59")]
    [InlineData(724, "12:04")]
    [InlineData(3600, "1:00:00")]
    [InlineData(36_125, "10:02:05")]
    public async Task The_duration_is_written_as_a_clock_shows_it(int seconds, string written)
    {
        YouTube.Answers(FakeProvider.Details("Tides") with { Duration = TimeSpan.FromSeconds(seconds) });

        await Library.Submit("BaOAjmj1Sdk");

        var note = await Vault.WaitForNote("Videomatic/Videos/Tides.md");
        Assert.Contains($"\nduration: \"{written}\"\n", note);
    }

    [Theory]
    [InlineData("```js-engine", @"\`\`\`js-engine")]
    [InlineData("~~~dataviewjs", @"\~\~\~dataviewjs")]
    [InlineData("Run `BUTTON[delete]` now", @"Run \`BUTTON\[delete\]\` now")]
    [InlineData("Tides\n```js-engine\nalert(1)\n```", @"Tides \`\`\`js-engine alert(1) \`\`\`")]
    [InlineData("Tides\u2028```\r\n\tmore", @"Tides \`\`\` more")]
    [InlineData("100%% ==sure== <img src=x> $x$ [[Link]] #tag", @"100\%\% \=\=sure\=\= \<img src\=x\> \$x\$ \[\[Link\]\] \#tag")]
    [InlineData(@"Back\slash *and* _under_ | pipe", @"Back\\slash \*and\* \_under\_ \| pipe")]
    public async Task A_title_cannot_form_code_or_anything_else_obsidian_acts_on(string title, string heading)
    {
        YouTube.Answers(FakeProvider.Details(title));

        var video = await Library.Submit("BaOAjmj1Sdk");
        await Library.WaitForNote(video);

        var note = await File.ReadAllTextAsync(Vault.At(Assert.Single(Vault.Notes())), Cancellation);
        var lines = note.Split('\n');
        var body = lines.SkipWhile(line => line != "---").Skip(1).SkipWhile(line => line != "---").Skip(1).ToList();
        Assert.Equal(["", $"# {heading}", "", "## My notes", "", "", "## Transcript", ""], body);
        Assert.DoesNotContain(lines, line => line.TrimStart().StartsWith("```", StringComparison.Ordinal)
            || line.TrimStart().StartsWith("~~~", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("He said \"no\" \\ yes: #1 - [done]")]
    [InlineData("---\ntags: [evil]")]
    [InlineData("'quoted' {braces} & *star* \U0001F30A ñ")]
    public async Task A_title_is_read_back_from_the_note_as_it_was_on_one_line(string title)
    {
        YouTube.Answers(FakeProvider.Details(title));

        var video = await Library.Submit("BaOAjmj1Sdk");
        var done = await Library.WaitForNote(video);

        Assert.Equal(title.Replace("\n", " ", StringComparison.Ordinal), done.Title);
    }

    [Theory]
    [InlineData("AC/DC: Live? <Yes> \"No\" | * \\", "AC DC Live Yes No")]
    [InlineData("Part #1 [of 2] ^top", "Part 1 of 2 top")]
    [InlineData("...hidden and trailing...", "hidden and trailing")]
    [InlineData("CON", "BaOAjmj1Sdk CON")]
    [InlineData("nul.txt", "BaOAjmj1Sdk nul.txt")]
    [InlineData("???", "BaOAjmj1Sdk")]
    public async Task A_title_is_made_safe_as_a_file_name(string title, string name)
    {
        YouTube.Answers(FakeProvider.Details(title));

        await Library.Submit("BaOAjmj1Sdk");

        await Vault.WaitForNote($"Videomatic/Videos/{name}.md");
    }

    [Fact]
    public async Task A_very_long_title_is_cut_between_characters()
    {
        var title = string.Concat(Enumerable.Repeat("\U0001F30A", 100));
        YouTube.Answers(FakeProvider.Details(title));

        var video = await Library.Submit("BaOAjmj1Sdk");
        var done = await Library.WaitForNote(video);

        var name = Path.GetFileNameWithoutExtension(Assert.Single(Vault.Notes()));
        Assert.Equal(string.Concat(Enumerable.Repeat("\U0001F30A", 37)), name);
        Assert.Equal(title, done.Title);
    }

    [Fact]
    public async Task Videos_with_one_title_get_notes_of_their_own_and_no_file_is_written_over()
    {
        await Vault.Write("Videomatic/Videos/tides.md", "Mine.");
        YouTube.Answers(FakeProvider.Details("Tides"));

        await Library.WaitForNote(await Library.Submit("BaOAjmj1Sdk"));
        await Library.WaitForNote(await Library.Submit("-aOAjmj1S_k"));

        Assert.Equal(
            ["Videomatic/Videos/Tides 2.md", "Videomatic/Videos/Tides 3.md", "Videomatic/Videos/tides.md"],
            Vault.Notes());
        Assert.Equal("Mine.", await File.ReadAllTextAsync(Vault.At("Videomatic/Videos/tides.md"), Cancellation));
    }

    [Fact]
    public async Task A_note_that_is_there_already_is_used_and_not_changed()
    {
        // As Obsidian rewrites properties after the person has edited them.
        const string Mine = """
            ---
            videomatic_id: BaOAjmj1Sdk
            title: >-
              My own
              title
            rating: 5
            ---
            My own words.
            """;
        await Vault.Write("Elsewhere/Mine.md", Mine);

        var done = await Library.WaitForNote(await Library.Submit("BaOAjmj1Sdk"));

        Assert.Equal("My own title", done.Title);
        Assert.Empty(Vault.Notes());
        Assert.Equal(Mine, await File.ReadAllTextAsync(Vault.At("Elsewhere/Mine.md"), Cancellation));
    }

    [Fact]
    public async Task Notes_in_the_trash_and_files_that_only_look_like_notes_are_passed_over()
    {
        await Vault.Write(".trash/Old.md", "---\nvideomatic_id: BaOAjmj1Sdk\n---\n");
        await Vault.Write("Broken.md", "---\nvideomatic_id: [BaOAjmj1Sdk\n---\n");
        await Vault.Write("Mention.md", "videomatic_id: BaOAjmj1Sdk\n");
        await Vault.Write("Open.md", "---\nvideomatic_id: BaOAjmj1Sdk\n");
        YouTube.Answers(FakeProvider.Details("Tides"));

        await Library.Submit("BaOAjmj1Sdk");

        await Vault.WaitForNote("Videomatic/Videos/Tides.md");
    }

    [Fact]
    public async Task A_video_whose_note_has_no_readable_title_has_none()
    {
        var video = await Library.Submit("BaOAjmj1Sdk");
        await Library.WaitForNote(video);

        await File.WriteAllTextAsync(
            Vault.At(Assert.Single(Vault.Notes())), "---\nvideomatic_id: BaOAjmj1Sdk\n---\n", Cancellation);

        Assert.Null((await Library.Get(video)).Title);
        Assert.Null(Assert.Single(await Library.List()).Title);
    }

    [Fact]
    public async Task A_note_in_a_linked_folder_is_found_and_links_that_loop_end_the_search()
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("Making links needs extra rights there.");
        }

        using var outside = new TemporaryFolder();
        await File.WriteAllTextAsync(
            Path.Combine(outside.Path, "Mine.md"), "---\nvideomatic_id: BaOAjmj1Sdk\ntitle: Mine\n---\n", Cancellation);
        Directory.CreateDirectory(Vault.At("a/b"));
        Directory.CreateSymbolicLink(Vault.At("a/b/back"), Vault.Path);
        Directory.CreateSymbolicLink(Vault.At("a/up"), "..");
        Directory.CreateSymbolicLink(Vault.At("z"), outside.Path);

        var done = await Library.WaitForNote(await Library.Submit("BaOAjmj1Sdk"));
        var other = await Library.WaitForNote(await Library.Submit("-aOAjmj1S_k"));

        Assert.Equal("Mine", done.Title);
        Assert.Equal("Video -aOAjmj1S_k", other.Title);
    }

    [Fact]
    public async Task Nothing_but_the_note_is_left_in_the_vault()
    {
        await Library.WaitForNote(await Library.Submit("BaOAjmj1Sdk"));

        Assert.Equal(
            [Vault.At("Videomatic/Videos/Video BaOAjmj1Sdk.md")],
            Directory.EnumerateFiles(Vault.Path, "*", SearchOption.AllDirectories));
    }
}
