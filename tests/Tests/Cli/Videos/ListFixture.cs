using Videomatic.Domain.Videos;
using Videomatic.Domain.Videos.Enumerations;
using Videomatic.Domain.Videos.ValueObjects;

using System.Text.Json;

namespace Videomatic.Tests.Cli.Videos;

public sealed class ListFixture(PostgresContainer postgres) : CommandLineTest(postgres)
{
    [Fact]
    public async Task An_empty_library_lists_no_videos()
    {
        PointAtApp();

        var list = await Videomatic.RunAsync(["videos", "list"]);

        Assert.Equal(Success, list.ExitCode);
        Assert.Empty(Items(list.Output));
    }

    [Fact]
    public async Task Every_video_is_listed_with_its_state_oldest_first()
    {
        PointAtApp();
        await Videomatic.RunAsync(["videos", "submit", "https://youtu.be/BaOAjmj1Sdk"]);
        await Videomatic.RunAsync(["videos", "submit", "https://youtu.be/-aOAjmj1S_k"]);

        var list = await Videomatic.RunAsync(["videos", "list"]);

        Assert.Equal(Success, list.ExitCode);
        Assert.Equal(["1 BaOAjmj1Sdk Submitted", "2 -aOAjmj1S_k Submitted"], Items(list.Output).Select(Shown));
    }

    [Fact]
    public async Task A_video_whose_note_is_written_is_shown_by_its_title()
    {
        YouTube.Answers(FakeProvider.Details("How Tides Really Work"));
        PointAtApp();
        await AddWithNoteAsync("BaOAjmj1Sdk");

        var list = await Videomatic.RunAsync(["videos", "list"]);
        var got = await Videomatic.RunAsync(["videos", "get", "1"]);

        Assert.Equal("1 BaOAjmj1Sdk DetailsFetched How Tides Really Work", Shown(Items(list.Output).Single()));
        Assert.Equal("1 BaOAjmj1Sdk DetailsFetched How Tides Really Work", Shown(Answer(got.Output)));
    }

    [Fact]
    public async Task A_moved_note_makes_no_difference_to_the_title()
    {
        YouTube.Answers(FakeProvider.Details("How Tides Really Work"));
        PointAtApp();
        var note = await AddWithNoteAsync("BaOAjmj1Sdk");
        File.Move(Vault.At(note.Value), Vault.At("Moved.md"));

        var list = await Videomatic.RunAsync(["videos", "list"]);

        Assert.Equal("1 BaOAjmj1Sdk DetailsFetched How Tides Really Work", Shown(Items(list.Output).Single()));
    }

    [Fact]
    public async Task A_vault_out_of_reach_makes_no_difference_to_the_title()
    {
        YouTube.Answers(FakeProvider.Details("How Tides Really Work"));
        PointAtApp();
        await AddWithNoteAsync("BaOAjmj1Sdk");
        using var unreachable = Vault.LimitRights(string.Empty, UnixFileMode.None);

        var list = await Videomatic.RunAsync(["videos", "list"]);
        var got = await Videomatic.RunAsync(["videos", "get", "1"]);

        Assert.Equal("1 BaOAjmj1Sdk DetailsFetched How Tides Really Work", Shown(Items(list.Output).Single()));
        Assert.Equal("1 BaOAjmj1Sdk DetailsFetched How Tides Really Work", Shown(Answer(got.Output)));
    }

    [Fact]
    public async Task A_video_that_failed_or_waits_for_another_attempt_says_why()
    {
        PointAtApp();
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

        var list = await Videomatic.RunAsync(["videos", "list"]);
        var got = await Videomatic.RunAsync(["videos", "get", "2"]);

        Assert.Equal(
            ["1 BaOAjmj1Sdk Failed Private video.", "2 -aOAjmj1S_k Submitted Unable to download webpage"],
            Items(list.Output).Select(item => $"{Shown(item)} {Reason(item)}"));
        Assert.Equal("Unable to download webpage", Reason(Answer(got.Output)));
    }

    [Fact]
    public async Task One_video_is_got_by_its_id()
    {
        PointAtApp();
        await Videomatic.RunAsync(["videos", "submit", "https://youtu.be/BaOAjmj1Sdk"]);
        await Videomatic.RunAsync(["videos", "submit", "https://youtu.be/-aOAjmj1S_k"]);

        var got = await Videomatic.RunAsync(["videos", "get", "2"]);

        Assert.Equal(Success, got.ExitCode);
        Assert.Equal("2 -aOAjmj1S_k Submitted", Shown(Answer(got.Output)));
    }

    [Fact]
    public async Task A_video_the_library_does_not_have_is_said_to_be_missing()
    {
        PointAtApp();

        var got = await Videomatic.RunAsync(["videos", "get", "12345"]);

        Assert.NotEqual(Success, got.ExitCode);
        Assert.Equal("There is no such Video.", got.Error.Trim());
    }

    private static JsonElement Answer(string output) => JsonDocument.Parse(output).RootElement;

    private static List<JsonElement> Items(string output) => [.. Answer(output).GetProperty("items").EnumerateArray()];

    // A Video's ID, Provider ID, state and title, as one line.
    private static string Shown(JsonElement video) => string.Join(
        ' ',
        new[] { video.GetProperty("id").ToString(), video.GetProperty("providerVideoId").GetString(), video.GetProperty("state").GetString(), video.GetProperty("title").GetString() }
            .Where(part => !string.IsNullOrEmpty(part)));

    private static string? Reason(JsonElement video) => video.GetProperty("reason").GetString();
}
