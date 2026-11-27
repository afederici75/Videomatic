using System.Globalization;
using Ardalis.Result;
using Microsoft.Extensions.DependencyInjection;
using Videomatic.Application.Videos;
using Videomatic.Domain.Videos.Enumerations;
using Videomatic.Domain.Videos.ValueObjects;

namespace Videomatic.Tests.Infrastructure.YouTube;

/// <summary>
/// How the app asks the <c>yt-dlp</c> program, which a script stands in for here, answering what the
/// real one answered.
/// </summary>
public sealed class YtDlpFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    private const string Address = "https://www.youtube.com/watch?v=BaOAjmj1Sdk";

    private static readonly ProviderVideoId Id = new(Provider.YouTube, "BaOAjmj1Sdk");

    private readonly TemporaryFolder _program = new();
    private readonly List<RunningApp> _apps = [];

    private string Script => Path.Combine(_program.Path, "yt-dlp");

    private string Arguments => Path.Combine(_program.Path, "arguments");

    private string ProcessId => Path.Combine(_program.Path, "pid");

    [Fact]
    public async Task The_details_of_a_video_are_read_from_what_the_program_prints()
    {
        var fetch = await Answering("""
            {"id": "BaOAjmj1Sdk", "title": "How Tides Really Work", "channel": "Kitchen Table Science",
             "upload_date": "20261014", "duration": 724, "live_status": "not_live", "formats": []}
            """);

        var details = await fetch();

        Assert.True(details.IsSuccess);
        Assert.Equal(
            new VideoDetails(
                "How Tides Really Work", "Kitchen Table Science", new DateOnly(2026, 10, 14),
                TimeSpan.FromSeconds(724)),
            details.Value);
        Assert.Equal(
            ["--ignore-config", "--js-runtimes", "node", "--no-warnings", "--no-playlist", "--dump-single-json",
                "--", Address],
            await File.ReadAllLinesAsync(Arguments, Cancellation));
    }

    [Theory]
    [InlineData("was_live")]
    [InlineData(null)]
    public async Task A_finished_stream_and_an_unmarked_video_are_accepted(string? liveStatus)
    {
        var status = liveStatus is null ? "null" : $"\"{liveStatus}\"";
        var fetch = await Answering($$"""{"title": "Tides", "uploader": "Someone", "live_status": {{status}}}""");

        var details = await fetch();

        Assert.Equal(new VideoDetails("Tides", "Someone", null, null), details.Value);
    }

    [Theory]
    [InlineData("is_live", "The video is live.")]
    [InlineData("is_upcoming", "The video is scheduled and has not started.")]
    [InlineData("post_live", "The live stream has just ended and is still being processed.")]
    public async Task A_video_that_is_not_finished_is_refused_for_good(string liveStatus, string reason)
    {
        var fetch = await Answering($$"""{"title": "Tides", "live_status": "{{liveStatus}}"}""");

        var details = await fetch();

        Assert.Equal(ResultStatus.Invalid, details.Status);
        Assert.Equal(reason, Assert.Single(details.ValidationErrors).ErrorMessage);
    }

    [Theory]
    [InlineData("This live stream recording is not available.")]
    [InlineData("Private video. Sign in if you've been granted access to this video")]
    [InlineData("This video has been removed for violating YouTube's Terms of Service")]
    [InlineData("This video is unavailable")]
    [InlineData("Video unavailable. This video is no longer available because the uploader has closed their account")]
    [InlineData("Sign in to confirm your age. This video may be inappropriate for some users.")]
    [InlineData("Join this channel to get access to members-only content like this video.")]
    [InlineData("This video requires payment to watch.")]
    [InlineData("This video is only available to Music Premium members")]
    [InlineData("The uploader has not made this video available in your country")]
    [InlineData("This video contains content from someone, who has blocked it in your country on copyright grounds")]
    [InlineData("This live event will begin in 2 days.")]
    [InlineData("Premieres in 3 hours")]
    public async Task A_lasting_refusal_is_not_worth_asking_again(string message)
    {
        var fetch = await Failing($"ERROR: [youtube] BaOAjmj1Sdk: {message}");

        var details = await fetch();

        Assert.Equal(ResultStatus.Invalid, details.Status);
        Assert.Equal(message, Assert.Single(details.ValidationErrors).ErrorMessage);
    }

    [Theory]
    [InlineData("Sign in to confirm you’re not a bot. Use --cookies-from-browser for the authentication.")]
    [InlineData("Video unavailable. This content isn't available, try again later. The current session has been rate-limited by YouTube for up to an hour.")]
    [InlineData("Unable to download API page: HTTP Error 429: Too Many Requests")]
    [InlineData("Unable to download webpage: [Errno -3] Temporary failure in name resolution")]
    [InlineData("The following content is not available on this app.")]
    [InlineData("Requested format is not available")]
    public async Task Trouble_that_may_pass_or_is_not_recognised_is_worth_asking_again(string message)
    {
        var fetch = await Failing($"ERROR: [youtube] BaOAjmj1Sdk: {message}");

        var details = await fetch();

        Assert.Equal(ResultStatus.Error, details.Status);
        Assert.Equal(message, Assert.Single(details.Errors));
    }

    [Theory]
    [InlineData("Traceback (most recent call last):\nKeyError: 'title'", "KeyError: 'title'")]
    [InlineData("", "yt-dlp stopped with exit code 1.")]
    public async Task A_program_that_breaks_says_what_it_can(string error, string reason)
    {
        var fetch = await Failing(error);

        var details = await fetch();

        Assert.Equal(ResultStatus.Error, details.Status);
        Assert.Equal(reason, Assert.Single(details.Errors));
    }

    [Fact]
    public async Task An_answer_that_is_no_video_is_worth_asking_again()
    {
        var fetch = await Answering("<html>");

        Assert.Equal(ResultStatus.Error, (await fetch()).Status);
    }

    [Fact]
    public async Task A_program_that_is_not_there_is_named()
    {
        var fetch = await Using(Script);

        var details = await fetch();

        Assert.Equal(ResultStatus.Error, details.Status);
        Assert.StartsWith("yt-dlp could not be started:", Assert.Single(details.Errors));
    }

    [Theory]
    [InlineData("exit 130")]
    [InlineData("exit 143")]
    [InlineData("echo 'ERROR: Interrupted by user' >&2\nexit 1")]
    public async Task A_program_interrupted_as_the_app_is_asked_to_stop_counts_as_giving_up(string script)
    {
        // Ctrl+C in the app's terminal reaches the program too, which may end first.
        await WriteProgram(script.Replace("\\n", "\n", StringComparison.Ordinal));
        var fetcher = await Fetcher(Script);
        using var stopping = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        var fetching = fetcher.Fetch(Id, Address, stopping.Token);
        await Task.Delay(TimeSpan.FromMilliseconds(300), Cancellation);

        await stopping.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fetching);
    }

    [Fact]
    public async Task A_program_interrupted_by_something_else_is_worth_asking_again()
    {
        var fetch = await Failing("ERROR: Interrupted by user");

        Assert.Equal(ResultStatus.Error, (await fetch()).Status);
    }

    [Fact]
    public async Task Giving_up_stops_the_program_before_returning()
    {
        await WriteProgram($"echo $$ > '{ProcessId}'\nexec sleep 60");
        var fetcher = await Fetcher(Script);
        using var givingUp = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        var fetching = fetcher.Fetch(Id, Address, givingUp.Token);
        await Wait.Until(
            () => File.Exists(ProcessId) && new FileInfo(ProcessId).Length > 0, "the program to start");
        var id = int.Parse(await File.ReadAllTextAsync(ProcessId, Cancellation), CultureInfo.InvariantCulture);

        await givingUp.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => fetching);
        Assert.False(Directory.Exists($"/proc/{id}"));
    }

    public override async ValueTask DisposeAsync()
    {
        foreach (var app in _apps)
        {
            await app.DisposeAsync();
        }

        await base.DisposeAsync();
        _program.Dispose();
    }

    private Task<Func<Task<Result<VideoDetails>>>> Answering(string output) =>
        Running($"printf '%s\\n' \"$@\" > '{Arguments}'\ncat <<'END'\n{output}\nEND");

    private Task<Func<Task<Result<VideoDetails>>>> Failing(string error) =>
        Running($"cat >&2 <<'END'\n{error}\nEND\nexit 1");

    private async Task<Func<Task<Result<VideoDetails>>>> Running(string script)
    {
        await WriteProgram(script);
        return await Using(Script);
    }

    private async Task<Func<Task<Result<VideoDetails>>>> Using(string path)
    {
        var fetcher = await Fetcher(path);
        return () => fetcher.Fetch(Id, Address, Cancellation);
    }

    // The app's own way of asking, once it is told where the program is.
    private async Task<IVideoDetailsFetcher> Fetcher(string path)
    {
        await StopApp();
        var app = RunningApp.Start(Settings with { Provider = null, YtDlpPath = path });
        _apps.Add(app);
        return app.Services.GetRequiredService<IVideoDetailsFetcher>();
    }

    private async Task WriteProgram(string script)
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
