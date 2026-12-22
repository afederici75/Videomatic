using Videomatic.Domain.Videos;
using Videomatic.Domain.Videos.Enumerations;
using Videomatic.Domain.Videos.ValueObjects;

namespace Videomatic.Tests.Application.Videos.EventHandlers;

/// <summary>A Video whose details are fetched gets its audio from the Worker, in the network lane.</summary>
public sealed class DownloadAudioHandlerFixture(PostgresContainer postgres) : OutboxTest(postgres)
{
    private readonly StoppedClock _clock = new();

    protected override bool FetchesDetails => true;

    protected override bool DownloadsAudio => true;

    [Fact]
    public async Task A_video_whose_details_are_fetched_gets_its_audio_and_the_download_job_succeeds()
    {
        var id = await AddAsync(NewVideo());

        var video = await UntilAsync(id, found => found.State == VideoState.AudioDownloaded);

        Assert.True(File.Exists(Path.Combine(Audio.Path, "BaOAjmj1Sdk.opus")));
        var download = DownloadJob(video);
        Assert.Equal((JobState.Succeeded, 1, JobProgress.Everything), (download.State, download.Attempts, download.Progress.Percent));
        Assert.Equal(["BaOAjmj1Sdk"], AudioFiles.Asked);
    }

    [Fact]
    public async Task How_far_the_download_has_got_is_on_its_job_while_it_runs()
    {
        var held = AudioFiles.HoldsNextAt(40);
        var id = await AddAsync(NewVideo());

        await held.Reached.Task.WaitAsync(TimeSpan.FromSeconds(10), Cancellation);
        var running = await UntilAsync(id, found => DownloadJob(found).Progress.Percent == 40);

        Assert.Equal((JobState.Running, "Downloading"), (DownloadJob(running).State, DownloadJob(running).Progress.Message));
        Assert.Equal(VideoState.DetailsFetched, running.State);
        held.Release();
        await UntilAsync(id, found => found.State == VideoState.AudioDownloaded);
    }

    [Fact]
    public async Task A_failed_attempt_is_recorded_on_the_job_and_leaves_no_audio()
    {
        AudioFiles.FailsNext("No connection.");
        var id = await AddAsync(NewVideo());

        var video = await UntilAsync(
            id, found => found.DownloadJobOrNull() is { State: JobState.Waiting, Attempts: 1 });

        Assert.Equal((VideoState.DetailsFetched, "No connection."), (video.State, DownloadJob(video).LastError));
        Assert.Empty(Directory.EnumerateFiles(Audio.Path));
    }

    [Fact]
    public async Task A_refusal_that_will_last_gives_the_job_up_and_the_quick_lane_fails_the_video()
    {
        AudioFiles.RefusesNext("This video has been removed.");
        var id = await AddAsync(NewVideo());

        var video = await UntilAsync(id, found => found.State == VideoState.Failed);

        Assert.Equal("This video has been removed.", video.FailureReason);
        Assert.Equal(JobState.Failed, DownloadJob(video).State);
    }

    private static Job DownloadJob(Video video) => video.Jobs.Single(job => job.Kind == JobKind.Download);

    private Video NewVideo() => Video.Create(new ProviderVideoId(Provider.YouTube, "BaOAjmj1Sdk"), _clock);

    private async Task<Video> UntilAsync(VideoId id, Func<Video, bool> condition)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        limit.CancelAfter(TimeSpan.FromSeconds(10));
        while (true)
        {
            if (await FindAsync(id) is { } video && condition(video))
            {
                return video;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(50), limit.Token);
        }
    }
}

internal static class DownloadJobTestExtensions
{
    public static Job? DownloadJobOrNull(this Video video) => video.Jobs.SingleOrDefault(job => job.Kind == JobKind.Download);
}
