using System.Globalization;
using Ardalis.Result;
using Microsoft.Extensions.DependencyInjection;
using Videomatic.Application.Videos;
using Videomatic.Domain.Videos.ValueObjects;

namespace Videomatic.Tests.Infrastructure.YouTube;

/// <summary>
/// How the app asks the <c>yt-dlp</c> program, which a script stands in for here, answering as the real
/// one does.
/// </summary>
public sealed class YouTubeProviderFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    private readonly TemporaryFolder _program = new();

    protected override string? YtDlpPath => Script;

    [Fact]
    public async Task The_details_of_a_video_are_read_from_what_the_program_prints()
    {
        await AnsweringAsync("""
            {"id": "BaOAjmj1Sdk", "title": "How Tides Really Work", "channel": "Kitchen Table Science",
             "upload_date": "20261014", "duration": 724.4, "live_status": "not_live", "formats": []}
            """);

        var result = await FetchDetailsAsync();

        Assert.True(result.IsSuccess);
        var details = result.Value;
        Assert.Equal(
            ("How Tides Really Work", "Kitchen Table Science", new DateOnly(2026, 10, 14), TimeSpan.FromSeconds(724)),
            (details.Title, details.Channel, details.Uploaded, details.Duration));
        Assert.Equal(
            ["--ignore-config", "--js-runtimes", "node", "--no-warnings", "--no-playlist", "--dump-single-json",
                "--", "https://www.youtube.com/watch?v=BaOAjmj1Sdk"],
            await File.ReadAllLinesAsync(Arguments, Cancellation));
    }

    [Theory]
    [InlineData("\"was_live\"")]
    [InlineData("null")]
    public async Task A_finished_stream_and_an_unmarked_video_are_accepted(string liveStatus)
    {
        await AnsweringAsync($$"""{"title": "Tides", "live_status": {{liveStatus}}}""");

        var details = (await FetchDetailsAsync()).Value;

        Assert.Equal(("Tides", null, null, null), (details.Title, details.Channel, details.Uploaded, details.Duration));
    }

    [Theory]
    [InlineData("is_live", "Cannot add a live video.")]
    [InlineData("is_upcoming", "Cannot add a video that has not started yet.")]
    [InlineData("post_live", "Cannot add a live stream that is still being processed.")]
    public async Task A_video_that_is_live_or_not_started_is_refused(string liveStatus, string reason)
    {
        await AnsweringAsync($$"""{"title": "Tides", "live_status": "{{liveStatus}}"}""");

        await AssertRefusedAsync(reason);
    }

    [Theory]
    [InlineData(
        "ERROR: [youtube] BaOAjmj1Sdk: Private video. Sign in if you've been granted access to this video",
        "Private video. Sign in if you've been granted access to this video")]
    [InlineData(
        "WARNING: Something else\nERROR: [youtube] BaOAjmj1Sdk: Video unavailable.\nIt was removed.",
        "Video unavailable. It was removed.")]
    [InlineData(
        "ERROR: [youtube] BaOAjmj1Sdk: Video unavailable. This video has been removed by the uploader",
        "Video unavailable. This video has been removed by the uploader")]
    [InlineData(
        "ERROR: [youtube] BaOAjmj1Sdk: This video is no longer available because the YouTube account associated with this video has been terminated.",
        "This video is no longer available because the YouTube account associated with this video has been terminated.")]
    [InlineData(
        "ERROR: [youtube] BaOAjmj1Sdk: Sign in to confirm your age. This video may be inappropriate for some users.",
        "Sign in to confirm your age. This video may be inappropriate for some users.")]
    [InlineData(
        "ERROR: [youtube] BaOAjmj1Sdk: Join this channel to get access to members-only content like this video, and other exclusive perks.",
        "Join this channel to get access to members-only content like this video, and other exclusive perks.")]
    [InlineData(
        "ERROR: [youtube] BaOAjmj1Sdk: This video requires payment to watch.",
        "This video requires payment to watch.")]
    [InlineData(
        "ERROR: [youtube] BaOAjmj1Sdk: Video unavailable. The uploader has not made this video available in your country",
        "Video unavailable. The uploader has not made this video available in your country")]
    [InlineData(
        "ERROR: [youtube] BaOAjmj1Sdk: This live event will begin in 3 hours.",
        "This live event will begin in 3 hours.")]
    [InlineData(
        "ERROR: [youtube] BaOAjmj1Sdk: Premieres in 2 days",
        "Premieres in 2 days")]
    public async Task A_video_the_provider_will_never_give_is_forbidden(string error, string reason)
    {
        await WriteProgramAsync($"cat >&2 <<'END'\n{error}\nEND\nexit 1");

        var result = await FetchDetailsAsync();

        Assert.Equal(ResultStatus.Forbidden, result.Status);
        Assert.Equal(reason, Assert.Single(result.Errors));
    }

    [Theory]
    [InlineData(
        "ERROR: [youtube] BaOAjmj1Sdk: Sign in to confirm you’re not a bot. Use --cookies-from-browser",
        "Sign in to confirm you’re not a bot. Use --cookies-from-browser")]
    [InlineData(
        "ERROR: [youtube] BaOAjmj1Sdk: Video unavailable. This content isn't available, try again later.",
        "Video unavailable. This content isn't available, try again later.")]
    [InlineData("ERROR: Unable to download webpage", "Unable to download webpage")]
    [InlineData("Traceback (most recent call last):\nKeyError: 'title'", "KeyError: 'title'")]
    [InlineData("", "yt-dlp stopped with exit code 1.")]
    public async Task A_program_that_fails_says_why(string error, string reason)
    {
        await WriteProgramAsync($"cat >&2 <<'END'\n{error}\nEND\nexit 1");

        await AssertFailsAsync(reason);
    }

    [Theory]
    [InlineData("printf '\\nERROR: Interrupted by user\\n' >&2\nexit 1")]
    [InlineData("kill -INT $$\nsleep 5")]
    public async Task A_program_stopped_by_ctrl_c_is_unavailable(string script)
    {
        await WriteProgramAsync(script);

        var result = await FetchDetailsAsync();

        Assert.Equal(ResultStatus.Unavailable, result.Status);
    }

    [Theory]
    [InlineData("<html>")]
    [InlineData("[]")]
    [InlineData("""{"channel": "Someone"}""")]
    [InlineData("""{"title": "  "}""")]
    public async Task An_answer_without_a_videos_details_is_a_failure(string answer)
    {
        await AnsweringAsync(answer);

        await AssertFailsAsync("yt-dlp answered with something that is not a video's details.");
    }

    [Fact]
    public async Task A_program_that_is_not_there_is_named()
    {
        var result = await FetchDetailsAsync();

        Assert.Equal(ResultStatus.Error, result.Status);
        Assert.StartsWith("yt-dlp could not be started:", Assert.Single(result.Errors));
    }

    [Fact]
    public async Task Giving_up_stops_the_program_before_returning()
    {
        await WriteProgramAsync($"echo $$ > '{ProcessId}'\nexec sleep 60");
        using var givingUp = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        var fetching = YouTubeProvider.FetchDetailsAsync(Id, givingUp.Token);
        await Wait.UntilAsync(() => File.Exists(ProcessId) && new FileInfo(ProcessId).Length > 0);
        var id = int.Parse(await File.ReadAllTextAsync(ProcessId, Cancellation), CultureInfo.InvariantCulture);

        await givingUp.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fetching);
        Assert.False(Directory.Exists($"/proc/{id}"));
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        _program.Dispose();
    }

    private string Script => Path.Combine(_program.Path, "yt-dlp");

    private string Arguments => Path.Combine(_program.Path, "arguments");

    private string ProcessId => Path.Combine(_program.Path, "pid");

    private static ProviderVideoId Id => ProviderVideoId.Parse("BaOAjmj1Sdk");

    // The app's own way of asking.
    private IVideoProvider YouTubeProvider => App.Services.GetRequiredService<IVideoProvider>();

    private Task<Result<VideoDetails>> FetchDetailsAsync() => YouTubeProvider.FetchDetailsAsync(Id, Cancellation);

    private async Task AssertFailsAsync(string reason)
    {
        var result = await FetchDetailsAsync();

        Assert.Equal(ResultStatus.Error, result.Status);
        Assert.Equal(reason, Assert.Single(result.Errors));
    }

    private async Task AssertRefusedAsync(string reason)
    {
        var result = await FetchDetailsAsync();

        Assert.Equal(ResultStatus.Invalid, result.Status);
        Assert.Equal(reason, Assert.Single(result.ValidationErrors).ErrorMessage);
    }

    private Task AnsweringAsync(string answer) =>
        WriteProgramAsync($"printf '%s\\n' \"$@\" > '{Arguments}'\ncat <<'END'\n{answer}\nEND");

    private async Task WriteProgramAsync(string script)
    {
        if (OperatingSystem.IsWindows())
        {
            Assert.Skip("The program standing in is a shell script.");
            return;
        }

        await File.WriteAllTextAsync(Script, $"#!/bin/sh\n{script}\n", Cancellation);
        File.SetUnixFileMode(Script, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }
}
