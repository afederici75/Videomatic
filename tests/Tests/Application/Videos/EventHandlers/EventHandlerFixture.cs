using Videomatic.Domain.Videos;
using Videomatic.Domain.Videos.Enumerations;
using Videomatic.Domain.Videos.ValueObjects;

namespace Videomatic.Tests.Application.Videos.EventHandlers;

/// <summary>Every event of a Video has a handler, which so far only says what happened.</summary>
public sealed class EventHandlerFixture(PostgresContainer postgres) : OutboxTest(postgres)
{
    private readonly StoppedClock _clock = new();

    [Fact]
    public async Task Each_of_a_videos_events_reaches_its_handler()
    {
        var id = await AddAsync(Video.Create(new ProviderVideoId(Provider.YouTube, "BaOAjmj1Sdk"), _clock));
        var jobs = new Dictionary<JobKind, JobId>();

        await ChangeAsync(id, video =>
        {
            jobs = video.Jobs.ToDictionary(job => job.Kind, job => job.Id);
            video.JobClaimed(JobKind.Details, _clock);
            video.JobReleased(JobKind.Details, null, _clock);
        });
        await ChangeAsync(id, video =>
        {
            video.JobClaimed(JobKind.Details, _clock);
            video.JobAttemptFailed(JobKind.Details, "No answer.", _clock);
        });
        _clock.Advance(TimeSpan.FromMinutes(1));
        await ChangeAsync(id, video =>
        {
            video.JobClaimed(JobKind.Details, _clock);
            video.JobGaveUp(JobKind.Details, "Private.", _clock);
            video.Failed();
        });
        await ChangeAsync(id, video => video.Submitted(_clock));
        await ChangeAsync(id, video =>
        {
            jobs = video.Jobs.ToDictionary(job => job.Kind, job => job.Id);
            video.JobClaimed(JobKind.Details, _clock);
            video.DetailsFetched(new NoteLocation("Videomatic/Videos/Tides.md"), _clock);
            video.JobClaimed(JobKind.Download, _clock);
            video.AudioDownloaded(_clock);
            video.JobClaimed(JobKind.Transcription, _clock);
            video.Transcribed(_clock);
            video.Deleting(_clock);
        });
        await ChangeAsync(id, video =>
        {
            video.JobClaimed(JobKind.Delete, _clock);
            video.Deleted();
        });

        await WaitForEventsAsync(saved => saved.All(e => e.Status == "Succeeded"));
        Assert.All(
            new Dictionary<string, string>
            {
                ["LogVideoCreatedHandler"] = $"Video {id} (YouTube BaOAjmj1Sdk) was created",
                ["LogVideoSubmittedHandler"] = $"Video {id} (YouTube BaOAjmj1Sdk) was submitted again",
                ["LogVideoDetailsFetchedHandler"] = $"Video {id} (YouTube BaOAjmj1Sdk) has its details",
                ["LogAudioDownloadedHandler"] = $"Video {id} (YouTube BaOAjmj1Sdk) has its audio",
                ["LogVideoTranscribedHandler"] = $"Video {id} (YouTube BaOAjmj1Sdk) has its Transcript",
                ["LogVideoFailedHandler"] = $"Video {id} (YouTube BaOAjmj1Sdk) failed",
                ["LogVideoDeletingHandler"] = $"Video {id} (YouTube BaOAjmj1Sdk) is being Deleted",
                ["LogVideoDeletedHandler"] = $"Video {id} (YouTube BaOAjmj1Sdk) was Deleted",
            },
            expected => Assert.Equal([expected.Value], LoggedBy(expected.Key)));
        Assert.Contains($"Job {jobs[JobKind.Transcription]} of Video {id} (YouTube BaOAjmj1Sdk) started an attempt", LoggedBy("LogJobClaimedHandler"));
        Assert.Single(LoggedBy("LogJobReleasedHandler"));
        Assert.Single(LoggedBy("LogJobAttemptFailedHandler"));
        Assert.Single(LoggedBy("LogJobGaveUpHandler"));
    }
}
