namespace Videomatic.Tests.Infrastructure.Queue;

public sealed class RestartFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    private const string Id = "BaOAjmj1Sdk";

    [Fact]
    public async Task A_job_stopped_by_a_shutdown_carries_on_at_the_next_start_without_using_an_attempt()
    {
        YouTube.HangsNext();
        var video = await Library.Submit(Id);
        await Wait.Until(() => YouTube.Asked.Count > 0, "the details Job to start");

        await RestartApp();
        var done = await Library.WaitForNote(video);

        Assert.Equal(1, Assert.Single(done.Jobs).Attempt);
        Assert.DoesNotContain(Logs.Entries, entry => entry.Level >= LogLevel.Error);
    }

    [Fact]
    public async Task A_job_cut_off_by_a_crash_is_claimed_again_once_its_lease_runs_out_and_has_used_an_attempt()
    {
        var video = await Crash(attempts: 1);

        StartApp();
        await Wait.AWhile();
        Assert.Single(YouTube.Asked);

        Time.Skip(TimeSpan.FromSeconds(61));
        var done = await Library.WaitForNote(video);
        Assert.Equal(2, Assert.Single(done.Jobs).Attempt);
    }

    [Fact]
    public async Task A_job_whose_last_attempt_crashed_fails_the_video()
    {
        var video = await Crash(attempts: 3);

        StartApp();
        Time.Skip(TimeSpan.FromSeconds(61));
        var failed = await Library.WaitForFailed(video);

        Assert.Equal("The last attempt stopped without finishing.", failed.Reason);
        Assert.Single(YouTube.Asked);
    }

    [Fact]
    public async Task A_lane_runs_one_job_at_a_time()
    {
        var held = YouTube.HoldsNext();
        var first = await Library.Submit(Id);
        var second = await Library.Submit("-aOAjmj1S_k");
        await Wait.Until(() => YouTube.Asked.Count > 0, "the first details Job to start");

        var waiting = await Library.WaitFor(second, now => now.Jobs.Count == 1, "the queued Job");
        await Wait.AWhile();

        Assert.Single(YouTube.Asked);
        Assert.Equal("Waiting for its turn.", waiting.Reason);
        held.SetResult(FakeProvider.Details("First"));
        await Library.WaitForNote(first);
        await Library.WaitForNote(second);
    }

    [Fact]
    public async Task The_next_video_waits_a_moment_before_youtube_is_asked_about_it()
    {
        await StopApp();
        Workers.PauseAtLeast = TimeSpan.FromSeconds(5);
        Workers.PauseAtMost = TimeSpan.FromSeconds(10);
        StartApp();
        var first = await Library.Submit(Id);
        await Library.WaitForNote(first);
        var second = await Library.Submit("-aOAjmj1S_k");

        Time.Skip(TimeSpan.FromSeconds(4));
        await Wait.AWhile();
        Assert.Single(YouTube.Asked);

        Time.Skip(TimeSpan.FromSeconds(7));
        await Library.WaitForNote(second);
    }

    [Fact]
    public async Task A_lease_is_renewed_while_the_work_goes_on()
    {
        await StopApp();
        Workers.Lease = TimeSpan.FromMilliseconds(600);
        StartApp();
        var held = YouTube.HoldsNext();
        var video = await Library.Submit(Id);
        await Wait.Until(() => YouTube.Asked.Count > 0, "the details Job to start");
        var first = await LeaseUntil();

        await Wait.Until(async () => await LeaseUntil() > first, "a renewal");
        held.SetResult(FakeProvider.Details("How Tides Really Work"));
        var done = await Library.WaitForNote(video);

        Assert.Equal(1, Assert.Single(done.Jobs).Attempt);
        Assert.Single(YouTube.Asked);
    }

    [Fact]
    public async Task A_worker_whose_job_was_taken_over_saves_nothing()
    {
        var held = YouTube.HoldsNext();
        var video = await Library.Submit(Id);
        await Wait.Until(() => YouTube.Asked.Count > 0, "the details Job to start");
        await Sql("""UPDATE "Jobs" SET "LeaseToken" = gen_random_uuid(), "LeaseUntil" = now() + interval '1 hour'""");

        held.SetResult(FakeProvider.Details("How Tides Really Work"));
        await Wait.Until(
            () => Logs.Entries.Any(entry => entry.Message.Contains("no longer held", StringComparison.Ordinal)),
            "the worker to drop the Job");

        var now = await Library.Get(video);
        Assert.Equal("Running", Assert.Single(now.Jobs).State);
        Assert.Null(now.Title);
    }

    [Fact]
    public async Task Finished_work_is_not_done_again_while_the_database_cannot_save_it()
    {
        await Sql("""
            CREATE FUNCTION refuse() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'away'; END $$;
            CREATE TRIGGER refuse_success BEFORE UPDATE ON "Jobs"
                FOR EACH ROW WHEN (NEW."State" = 'Succeeded') EXECUTE FUNCTION refuse();
            """);
        var video = await Library.Submit(Id);
        await Wait.Until(
            () => Logs.Entries.Count(entry => entry.Message.Contains("cannot be saved yet", StringComparison.Ordinal)) > 2,
            "saving to be tried again");

        await Sql("""DROP TRIGGER refuse_success ON "Jobs" """);
        var done = await Library.WaitForNote(video);

        Assert.Equal(1, Assert.Single(done.Jobs).Attempt);
        Assert.Single(YouTube.Asked);
        Assert.Single(Vault.Notes());
    }

    [Fact]
    public async Task An_event_delivered_again_queues_no_second_job()
    {
        var video = await Library.Submit(Id);
        await Library.WaitForNote(video);

        await Sql("""UPDATE "OutboxMessages" SET "DeliveredOn" = NULL""");
        await Wait.Until(
            async () => await Database.Read<long>(
                ConnectionString, """SELECT count(*) FROM "OutboxMessages" WHERE "DeliveredOn" IS NULL""") == 0,
            "the event to be delivered again");

        await Library.WaitForNote(video);
        Assert.Equal(1L, await Database.Read<long>(ConnectionString, """SELECT count(*) FROM "Jobs" """));
        Assert.Single(Vault.Notes());
    }

    [Fact]
    public async Task Delivered_events_are_removed_after_a_week()
    {
        await StopApp();
        Workers.CleanupInterval = TimeSpan.FromHours(1);
        StartApp();
        await Library.WaitForNote(await Library.Submit(Id));

        Time.Skip(TimeSpan.FromDays(6));
        await Wait.AWhile();
        Assert.Equal(1L, await Events());

        Time.Skip(TimeSpan.FromDays(2));
        await Wait.Until(async () => await Events() == 0, "the event to be removed");
    }

    private Task<long> Events() =>
        Database.Read<long>(ConnectionString, """SELECT count(*) FROM "OutboxMessages" """);

    private Task<DateTime> LeaseUntil() =>
        Database.Read<DateTime>(ConnectionString, """SELECT "LeaseUntil" FROM "Jobs" """);

    private Task Sql(string sql) => Database.Run(ConnectionString, sql);

    // The database as an app that stopped dead in the middle of an attempt would leave it.
    private async Task<SubmitVideoResponse> Crash(int attempts)
    {
        YouTube.HangsNext();
        var video = await Library.Submit(Id);
        await Wait.Until(() => YouTube.Asked.Count > 0, "the details Job to start");
        await StopApp();
        await Sql($"""
            UPDATE "Jobs" SET "State" = 'Running', "Attempts" = {attempts},
                "LeaseToken" = gen_random_uuid(), "LeaseUntil" = now() + interval '1 minute'
            """);
        return video;
    }
}
