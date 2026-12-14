using Videomatic.Application.Videos.Commands;
using Videomatic.Application.Videos.Queries;
using Videomatic.Cli;
using Videomatic.Cli.Client;
using Videomatic.Cli.Videos;

namespace Videomatic.Tests.Cli.Videos;

/// <summary>What watching an Import shows, for what the real app would take minutes to get into.</summary>
public sealed class ImportWatcherFixture
{
    private static readonly SubmitVideoCommand.Response Added =
        new(1, "youtube", "BaOAjmj1Sdk", "https://www.youtube.com/watch?v=BaOAjmj1Sdk", "Submitted");

    private readonly FakeApi _api = new();
    private readonly List<string> _shown = [];

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_job_that_waits_for_another_attempt_says_why()
    {
        _api.Next(Video("Submitted", new("Details", "Waiting", 0, "Waiting", 1, TimeSpan.Zero, "Unable to download webpage")));
        _api.Next(Video("DetailsFetched", new("Details", "Succeeded", 100, "Done", 2, TimeSpan.FromSeconds(65), null)));

        var exitCode = await Watch(Cancellation);

        Assert.Equal(ExitCode.Success, exitCode);
        Assert.Contains("  · Details   waiting: Unable to download webpage", _shown);
        Assert.Contains("  ✓ Details   1m 5s", _shown);
    }

    [Fact]
    public async Task A_later_attempt_is_numbered()
    {
        _api.Next(Video("Submitted", new("Details", "Running", 0, "Starting", 2, null, "Unable to download webpage")));
        _api.Next(Video("DetailsFetched", new("Details", "Succeeded", 100, "Done", 2, TimeSpan.FromSeconds(3), null)));

        await Watch(Cancellation);

        Assert.Contains("  › Details   attempt 2", _shown);
    }

    [Fact]
    public async Task A_job_that_gave_up_is_watched_until_the_video_has_failed()
    {
        var gaveUp = new GetVideoQuery.JobItem("Details", "Failed", 0, "Gave up", 3, TimeSpan.Zero, "Private video.");
        _api.Next(Video("Submitted", gaveUp));
        _api.Next(Video("Failed", gaveUp));

        var exitCode = await Watch(Cancellation);

        Assert.Equal(ExitCode.ImportFailed, exitCode);
        Assert.Equal(0, _api.Left);
    }

    [Fact]
    public async Task An_app_out_of_reach_is_said_to_be_and_asked_again()
    {
        _api.Next(new AppUnreachableException("Cannot reach the app at http://localhost:5080"));
        _api.Next(Video("DetailsFetched", new("Details", "Succeeded", 100, "Done", 1, TimeSpan.FromSeconds(3), null)));

        var exitCode = await Watch(Cancellation);

        Assert.Equal(ExitCode.Success, exitCode);
        Assert.Contains("Cannot reach the app at http://localhost:5080. Trying again.", _shown);
    }

    [Fact]
    public async Task Stopping_says_that_the_import_carries_on()
    {
        using var stopping = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        _api.Next(Video("Submitted", new("Details", "Running", 0, "Starting", 1, null, null)), then: stopping.Cancel);

        var exitCode = await Watch(stopping.Token);

        Assert.Equal(ExitCode.Error, exitCode);
        Assert.Equal("Stopped watching. The import carries on.", _shown[^1]);
    }

    private Task<int> Watch(CancellationToken cancellationToken) =>
        new ImportWatcher(_api, TimeSpan.Zero).Watch(Added, _shown.AddRange, cancellationToken);

    private static GetVideoQuery.Response Video(string state, GetVideoQuery.JobItem details) =>
        new(1, "youtube", "BaOAjmj1Sdk", Added.Address, Title: null, state, Reason: null, [details]);
}
