using Videomatic.Domain.Videos;
using Videomatic.Domain.Videos.Enumerations;
using Videomatic.Domain.Videos.ValueObjects;

namespace Videomatic.Tests.Cli.Videos;

public sealed class ListFixture(PostgresContainer postgres) : CommandLineTest(postgres)
{
    [Fact]
    public async Task An_empty_library_says_how_to_add_a_video()
    {
        await SignIn();

        var list = await Videomatic.Run(["videos", "list"]);

        Assert.Equal(Success, list.ExitCode);
        Assert.Equal("No videos yet. Add one: videomatic videos add <address>", list.Output.Trim());
    }

    [Fact]
    public async Task Every_video_is_listed_with_its_state_oldest_first()
    {
        await SignIn();
        await AddSubmittedAsync("BaOAjmj1Sdk");
        await AddSubmittedAsync("-aOAjmj1S_k");

        var list = await Videomatic.Run(["videos", "list"]);

        Assert.Equal(Success, list.ExitCode);
        Assert.Equal(
            ["ID    Provider ID  State            Title", "1     BaOAjmj1Sdk  Submitted", "2     -aOAjmj1S_k  Submitted"],
            Lines(list.Output));
    }

    [Fact]
    public async Task A_video_whose_note_is_written_is_shown_by_its_title()
    {
        YouTube.Answers(FakeProvider.Details("How Tides Really Work"));
        await SignIn();
        await AddWithNoteAsync("BaOAjmj1Sdk");

        var list = await Videomatic.Run(["videos", "list"]);
        var got = await Videomatic.Run(["videos", "get", "1"]);

        string[] expected =
        [
            "ID    Provider ID  State            Title",
            "1     BaOAjmj1Sdk  DetailsFetched   How Tides Really Work",
        ];
        Assert.Equal(expected, Lines(list.Output));
        Assert.Equal(expected, Lines(got.Output));
    }

    [Fact]
    public async Task A_moved_note_shows_no_title()
    {
        await SignIn();
        var note = await AddWithNoteAsync("BaOAjmj1Sdk");
        File.Move(Vault.At(note.Value), Vault.At("Moved.md"));

        var list = await Videomatic.Run(["videos", "list"]);

        Assert.Equal("1     BaOAjmj1Sdk  DetailsFetched", Lines(list.Output)[1]);
    }

    [Fact]
    public async Task A_video_that_failed_or_waits_for_another_attempt_says_why()
    {
        await SignIn();
        var failed = await AddAsync(Video.Create(ProviderVideoId.Parse("BaOAjmj1Sdk"), TimeProvider.System));
        await ChangeAsync(failed, video =>
        {
            video.JobClaimed(JobKind.Details, TimeProvider.System);
            video.JobGaveUp(JobKind.Details, "Private video.", TimeProvider.System);
            video.Failed();
        });
        var waiting = await AddAsync(Video.Create(ProviderVideoId.Parse("-aOAjmj1S_k"), TimeProvider.System));
        await ChangeAsync(waiting, video =>
        {
            video.JobClaimed(JobKind.Details, TimeProvider.System);
            video.JobAttemptFailed(JobKind.Details, "Unable to download webpage", TimeProvider.System);
        });

        var list = await Videomatic.Run(["videos", "list"]);
        var got = await Videomatic.Run(["videos", "get", "2"]);

        Assert.Equal(
            [
                "ID    Provider ID  State            Title",
                "1     BaOAjmj1Sdk  Failed",
                "                   Private video.",
                "2     -aOAjmj1S_k  Submitted",
                "                   Unable to download webpage",
            ],
            Lines(list.Output));
        Assert.Equal("                   Unable to download webpage", Lines(got.Output)[2]);
    }

    [Fact]
    public async Task One_video_is_got_by_its_id()
    {
        await SignIn();
        await AddSubmittedAsync("BaOAjmj1Sdk");
        await AddSubmittedAsync("-aOAjmj1S_k");

        var got = await Videomatic.Run(["videos", "get", "2"]);

        Assert.Equal(Success, got.ExitCode);
        Assert.Equal(
            ["ID    Provider ID  State            Title", "2     -aOAjmj1S_k  Submitted"],
            Lines(got.Output));
    }

    [Fact]
    public async Task A_video_the_library_does_not_have_is_said_to_be_missing()
    {
        await SignIn();

        var got = await Videomatic.Run(["videos", "get", "12345"]);

        Assert.NotEqual(Success, got.ExitCode);
        Assert.Equal("There is no such Video.", got.Error.Trim());
    }

    private Task AddSubmittedAsync(string youTubeId) =>
        AddAsync(Video.Create(ProviderVideoId.Parse(youTubeId), TimeProvider.System));

    private static string[] Lines(string output) =>
        [.. output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.TrimEnd())];
}
