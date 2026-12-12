using Ardalis.Result;
using Videomatic.Application.Videos.Services;
using Videomatic.Domain.Videos;
using Videomatic.Domain.Videos.Enumerations;
using Videomatic.Domain.Videos.ValueObjects;

namespace Videomatic.Tests.Application.Videos.EventHandlers;

/// <summary>A new Video gets its details and its note from the Worker, in the network lane.</summary>
public sealed class FetchDetailsHandlerFixture(PostgresContainer postgres) : OutboxTest(postgres)
{
    private readonly StoppedClock _clock = new();

    protected override bool FetchesDetails => true;

    protected override TimeSpan? RenewalInterval => TimeSpan.FromMilliseconds(200);

    [Fact]
    public async Task A_new_video_gets_its_note_and_its_details_job_succeeds()
    {
        var id = await AddAsync(NewVideo());

        var video = await UntilAsync(id, found => found.State == VideoState.DetailsFetched);

        var note = await Vault.WaitForNoteAsync(video.NoteLocation!.Value);
        Assert.Contains("Video BaOAjmj1Sdk", note);
        var details = DetailsJob(video);
        Assert.Equal((JobState.Succeeded, 1), (details.State, details.Attempts));
    }

    [Fact]
    public async Task A_failed_attempt_is_recorded_on_the_job_and_leaves_the_note_unwritten()
    {
        YouTube.FailsNext("No connection.");
        var id = await AddAsync(NewVideo());

        var video = await UntilAsync(id, found => DetailsJob(found).State == JobState.Waiting && DetailsJob(found).Attempts == 1);

        Assert.Equal((VideoState.Submitted, "No connection."), (video.State, DetailsJob(video).LastError));
        Assert.Null(video.NoteLocation);
    }

    [Fact]
    public async Task A_refusal_that_will_last_gives_the_job_up_and_the_quick_lane_fails_the_video()
    {
        YouTube.RefusesNext("This video is private.");
        var id = await AddAsync(NewVideo());

        var video = await UntilAsync(id, found => found.State == VideoState.Failed);

        Assert.Equal("This video is private.", video.FailureReason);
        Assert.Equal(JobState.Failed, DetailsJob(video).State);
    }

    [Fact]
    public async Task A_failed_video_submitted_again_gets_its_details_and_note()
    {
        YouTube.RefusesNext("This video is private.");
        var id = await AddAsync(NewVideo());
        await UntilAsync(id, found => found.State == VideoState.Failed);

        await ChangeAsync(id, video => video.Submitted(_clock));

        var video = await UntilAsync(id, found => found.State == VideoState.DetailsFetched);
        Assert.Null(video.FailureReason);
        await Vault.WaitForNoteAsync(video.NoteLocation!.Value);
    }

    [Fact]
    public async Task A_quick_event_is_handled_while_a_slow_step_is_still_at_work()
    {
        var held = YouTube.HoldsNext();
        var id = await AddAsync(NewVideo());

        await UntilAsync(id, found => DetailsJob(found).State == JobState.Running);

        // The claim raised an event of its own, which the quick lane handles though the network lane is busy.
        var events = await WaitForEventsAsync(
            saved => saved.Any(e => e is { Type: "JobClaimedEvent", Status: "Succeeded" }));
        Assert.Equal("Waiting", events.Single(e => e.Type == "VideoCreatedEvent").Status);
        held.SetResult(Result.Success(FakeProvider.Details("Tides")));
        await UntilAsync(id, found => found.State == VideoState.DetailsFetched);
    }

    [Fact]
    public async Task A_slow_step_keeps_its_event_and_its_job_leased_while_it_is_at_work()
    {
        var held = YouTube.HoldsNext();
        var id = await AddAsync(NewVideo());
        var running = await UntilAsync(id, found => DetailsJob(found).State == JobState.Running);
        var leaseBefore = DetailsJob(running).LeaseUntil;
        var holdBefore = await EventHeldUntilAsync("VideoCreatedEvent");

        var renewed = await UntilAsync(id, found => DetailsJob(found).LeaseUntil > leaseBefore);

        Assert.True(DetailsJob(renewed).LeaseUntil > leaseBefore);
        // The event's hold is renewed just before the Job's lease, so one tick may fall between the two reads.
        await Wait.UntilAsync(() => EventHeldUntilAsync("VideoCreatedEvent").GetAwaiter().GetResult() > holdBefore);
        held.SetResult(Result.Success(FakeProvider.Details("Tides")));
    }

    [Fact]
    public async Task A_delete_stops_the_slow_step_without_failing_it_and_leaves_no_note()
    {
        var held = YouTube.HoldsNext();
        var id = await AddAsync(NewVideo());
        await UntilAsync(id, found => DetailsJob(found).State == JobState.Running);

        await ChangeAsync(id, video => video.Deleting(_clock));

        var events = await WaitForEventsAsync(
            saved => saved.Any(e => e is { Type: "VideoCreatedEvent", Status: "Succeeded" }));
        var created = events.Single(e => e.Type == "VideoCreatedEvent");
        Assert.Equal((0, null), (created.AttemptCount, created.Error));
        var video = (await FindAsync(id))!;
        Assert.Equal((VideoState.Deleting, JobState.Stopped), (video.State, DetailsJob(video).State));
        Assert.Null(video.NoteLocation);
        Assert.False(Directory.Exists(Vault.At("Videomatic/Videos")) && Directory.EnumerateFiles(Vault.At("Videomatic/Videos")).Any());
        Assert.False(held.Task.IsCompleted);
    }

    private static Job DetailsJob(Video video) => video.Jobs.Single(job => job.Kind == JobKind.Details);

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

    private async Task<DateTimeOffset> EventHeldUntilAsync(string type)
    {
        await using var connection = new Npgsql.NpgsqlConnection(ConnectionString);
        await connection.OpenAsync(Cancellation);
        await using var command = new Npgsql.NpgsqlCommand(
            """SELECT "ClaimedUntil" FROM "OutboxMessages" WHERE "Type" = @type""", connection);
        command.Parameters.AddWithValue("type", type);
        await using var rows = await command.ExecuteReaderAsync(Cancellation);
        await rows.ReadAsync(Cancellation);
        return rows.GetFieldValue<DateTimeOffset>(0);
    }
}
