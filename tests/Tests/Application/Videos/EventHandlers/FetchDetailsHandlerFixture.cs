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
    public async Task The_details_are_saved_on_the_video_as_the_provider_gave_them()
    {
        var details = new VideoDetails("How Tides Really Work", "Kitchen Table Science", new DateOnly(2026, 10, 14), TimeSpan.FromSeconds(724));
        YouTube.Answers(details);
        var id = await AddAsync(NewVideo());

        var video = await UntilAsync(id, found => found.State == VideoState.DetailsFetched);

        Assert.Equal(details, video.Details);
    }

    [Fact]
    public async Task A_failed_attempt_saves_no_details()
    {
        YouTube.FailsNext("No connection.");
        var id = await AddAsync(NewVideo());

        var video = await UntilAsync(id, found => DetailsJob(found).Attempts == 1);

        Assert.Null(video.Details);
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

        await ChangeAsync(id, video => video.ImportRestarted(_clock));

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
        Assert.Equal("Waiting", events.Single(e => e.Type == "VideoImportStartedEvent").Status);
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
        var holdBefore = await EventHeldUntilAsync("VideoImportStartedEvent");

        var renewed = await UntilAsync(id, found => DetailsJob(found).LeaseUntil > leaseBefore);

        Assert.True(DetailsJob(renewed).LeaseUntil > leaseBefore);
        // The event's hold is renewed just before the Job's lease, so one tick may fall between the two reads.
        await Wait.UntilAsync(() => EventHeldUntilAsync("VideoImportStartedEvent").GetAwaiter().GetResult() > holdBefore);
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
            saved => saved.Any(e => e is { Type: "VideoImportStartedEvent", Status: "Succeeded" }));
        var created = events.Single(e => e.Type == "VideoImportStartedEvent");
        Assert.Equal((0, null), (created.AttemptCount, created.Error));
        var video = (await FindAsync(id))!;
        Assert.Equal((VideoState.Deleting, JobState.Stopped), (video.State, DetailsJob(video).State));
        Assert.Null(video.NoteLocation);
        Assert.False(Directory.Exists(Vault.At("Videomatic/Videos")) && Directory.EnumerateFiles(Vault.At("Videomatic/Videos")).Any());
        Assert.False(held.Task.IsCompleted);
    }

    [Fact]
    public async Task A_failed_attempts_event_is_handed_out_again_at_the_jobs_next_start()
    {
        YouTube.FailsNext("No connection.");
        var id = await AddAsync(NewVideo());
        var failed = await UntilAsync(id, found => DetailsJob(found).State == JobState.Waiting && DetailsJob(found).Attempts == 1);

        var events = await WaitForEventsAsync(saved => saved.Any(e => e.Type == "VideoImportStartedEvent" && e.Status == "Waiting"));
        Assert.Equal((0, null), (events.Single(e => e.Type == "VideoImportStartedEvent").AttemptCount, events.Single(e => e.Type == "VideoImportStartedEvent").Error));
        Assert.Equal(DetailsJob(failed).EarliestStart, await EventTimeAsync("DueOn", "VideoImportStartedEvent"));

        // The next start is a minute away, so the test brings it and the event forward together.
        await RunSqlAsync("""UPDATE "Jobs" SET "EarliestStart" = now(); UPDATE "OutboxMessages" SET "DueOn" = now() WHERE "Type" = 'VideoImportStartedEvent'; SELECT pg_notify('outbox_saved', '')""");

        var video = await UntilAsync(id, found => found.State == VideoState.DetailsFetched);
        Assert.Equal(2, DetailsJob(video).Attempts);
    }

    [Fact]
    public async Task A_shutdown_hands_the_attempt_back_unused_and_the_next_start_runs_it()
    {
        var held = YouTube.HoldsNext();
        var id = await AddAsync(NewVideo());
        await UntilAsync(id, found => DetailsJob(found).State == JobState.Running);

        await RestartAppAsync();

        var video = await UntilAsync(id, found => found.State == VideoState.DetailsFetched);
        Assert.Equal(1, DetailsJob(video).Attempts);
        var events = await WaitForEventsAsync(saved => saved.Any(e => e.Type == "JobReleasedEvent"));
        var created = events.Single(e => e.Type == "VideoImportStartedEvent");
        Assert.Equal((0, null), (created.AttemptCount, created.Error));
        Assert.False(held.Task.IsCompleted);
    }

    [Fact]
    public async Task A_job_still_held_by_a_lease_is_left_alone_and_its_event_waits_for_the_lease_to_end()
    {
        // As after a crash: the Job is Running, and its lease has about two seconds left.
        var clock = new StoppedClock(DateTimeOffset.UtcNow - TimeSpan.FromSeconds(58));
        var video = Video.Create(new ProviderVideoId(Provider.YouTube, "BaOAjmj1Sdk"), clock);
        video.JobClaimed(JobKind.Details, clock);
        var id = await AddAsync(video);

        var fetched = await UntilAsync(id, found => found.State == VideoState.DetailsFetched);

        Assert.Equal(2, DetailsJob(fetched).Attempts);
        var events = await WaitForEventsAsync(saved => saved.Any(e => e is { Type: "VideoImportStartedEvent", Status: "Succeeded" }));
        var created = events.Single(e => e.Type == "VideoImportStartedEvent");
        Assert.Equal((0, null), (created.AttemptCount, created.Error));
        Assert.Single(YouTube.Asked);
    }

    [Fact]
    public async Task A_job_whose_last_attempt_was_lost_in_a_crash_gives_up_and_fails_the_video()
    {
        var clock = new StoppedClock(DateTimeOffset.UtcNow - TimeSpan.FromMinutes(10));
        var video = Video.Create(new ProviderVideoId(Provider.YouTube, "BaOAjmj1Sdk"), clock);
        video.JobClaimed(JobKind.Details, clock);
        clock.Advance(TimeSpan.FromMinutes(5));
        video.JobClaimed(JobKind.Details, clock);
        clock.Advance(TimeSpan.FromMinutes(2));
        video.JobClaimed(JobKind.Details, clock);
        var id = await AddAsync(video);

        var failed = await UntilAsync(id, found => found.State == VideoState.Failed);

        Assert.Equal("The app stopped during the last attempt.", failed.FailureReason);
        Assert.Equal((JobState.Failed, 3), (DetailsJob(failed).State, DetailsJob(failed).Attempts));
        Assert.Empty(YouTube.Asked);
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

    private Task<DateTimeOffset> EventHeldUntilAsync(string type) => EventTimeAsync("ClaimedUntil", type);

    private async Task<DateTimeOffset> EventTimeAsync(string column, string type)
    {
        await using var connection = new Npgsql.NpgsqlConnection(ConnectionString);
        await connection.OpenAsync(Cancellation);
        await using var command = new Npgsql.NpgsqlCommand(
            $"""SELECT "{column}" FROM "OutboxMessages" WHERE "Type" = @type""", connection);
        command.Parameters.AddWithValue("type", type);
        await using var rows = await command.ExecuteReaderAsync(Cancellation);
        await rows.ReadAsync(Cancellation);
        return rows.GetFieldValue<DateTimeOffset>(0);
    }
}
