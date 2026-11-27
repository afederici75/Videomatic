namespace Videomatic.Tests.Application.Jobs;

public sealed class FailingFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    private const string Id = "BaOAjmj1Sdk";
    private const string Lost = "Unable to download API page: Connection reset by peer";
    private const string Private = "Private video. Sign in if you've been granted access to this video";

    [Fact]
    public async Task A_lasting_refusal_fails_the_video_at_once_and_keeps_the_reason()
    {
        YouTube.RefusesNext(Private);

        var video = await Library.Submit(Id);
        var failed = await Library.WaitForFailed(video);

        Assert.Equal(Private, failed.Reason);
        var job = Assert.Single(failed.Jobs);
        Assert.Equal(("Failed", 1, Private), (job.State, job.Attempt, job.Error));
        Assert.Null(failed.Title);
        Assert.Empty(Vault.Notes());
        Assert.Equal(Private, Assert.Single(await Library.List()).Reason);
    }

    [Fact]
    public async Task Trouble_that_may_pass_is_tried_again_after_a_minute_and_then_after_five()
    {
        YouTube.FailsNext(Lost);
        YouTube.FailsNext(Lost);
        var video = await Library.Submit(Id);
        var waiting = await Library.WaitFor(video, now => now.Jobs is [{ State: "Waiting", Attempt: 1 }], "a first failure");
        Assert.Equal("Importing", waiting.State);
        Assert.Equal(Lost, waiting.Reason);

        Time.Skip(TimeSpan.FromSeconds(50));
        await Wait.AWhile();
        Assert.Single(YouTube.Asked);

        Time.Skip(TimeSpan.FromSeconds(15));
        await Library.WaitFor(video, now => now.Jobs is [{ State: "Waiting", Attempt: 2 }], "a second failure");

        Time.Skip(TimeSpan.FromMinutes(4));
        await Wait.AWhile();
        Assert.Equal(2, YouTube.Asked.Count);

        Time.Skip(TimeSpan.FromMinutes(1.25));
        var done = await Library.WaitForNote(video);
        Assert.Equal(3, Assert.Single(done.Jobs).Attempt);
        Assert.Null(done.Reason);
    }

    [Fact]
    public async Task The_third_failed_attempt_fails_the_video()
    {
        YouTube.FailsNext("first");
        YouTube.FailsNext("second");
        YouTube.FailsNext("third");
        var video = await Library.Submit(Id);
        await Library.WaitFor(video, now => now.Jobs is [{ State: "Waiting", Attempt: 1 }], "a first failure");
        Time.Skip(TimeSpan.FromMinutes(1.1));
        await Library.WaitFor(video, now => now.Jobs is [{ State: "Waiting", Attempt: 2 }], "a second failure");
        Time.Skip(TimeSpan.FromMinutes(5.1));

        var failed = await Library.WaitForFailed(video);

        Assert.Equal("third", failed.Reason);
        Assert.Equal(3, YouTube.Asked.Count);
    }

    [Fact]
    public async Task An_unexpected_crash_uses_an_attempt_and_is_logged_as_an_error()
    {
        YouTube.AnswersNext(_ => throw new InvalidOperationException("Something nobody expected."));

        var video = await Library.Submit(Id);
        var waiting = await Library.WaitFor(video, now => now.Jobs is [{ State: "Waiting", Attempt: 1 }], "a failure");

        Assert.Equal("Something nobody expected.", waiting.Reason);
        Assert.Contains(Logs.Entries, entry => entry.Level == LogLevel.Error
            && entry.Error!.Contains("Something nobody expected.", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_retry_is_logged_as_a_warning_and_giving_up_as_an_error()
    {
        YouTube.FailsNext(Lost);
        var video = await Library.Submit(Id);
        await Library.WaitFor(video, now => now.Jobs is [{ State: "Waiting", Attempt: 1 }], "a failure");

        Assert.Contains(Logs.Entries, entry => entry.Level == LogLevel.Warning
            && entry.Message.Contains("will retry", StringComparison.Ordinal));
        Assert.DoesNotContain(Logs.Entries, entry => entry.Level >= LogLevel.Error);

        YouTube.RefusesNext(Private);
        Time.Skip(TimeSpan.FromMinutes(1.1));
        await Library.WaitForFailed(video);

        var error = Assert.Single(Logs.Entries, entry => entry.Level == LogLevel.Error);
        Assert.Contains("gave up", error.Message);
        Assert.Contains(new KeyValuePair<string, object?>("VideoId", video.Id.Value), error.Values);
    }

    [Fact]
    public async Task Adding_a_failed_video_again_starts_over_on_the_same_video()
    {
        YouTube.RefusesNext(Private);
        var first = await Library.Submit(Id);
        await Library.WaitForFailed(first);
        var held = YouTube.HoldsNext();

        var again = await Library.Submit($"https://www.youtube.com/watch?v={Id}");

        Assert.Equal(first.Id, again.Id);
        Assert.Equal("Importing", again.State);
        var started = await Library.WaitFor(again, now => now.Jobs is [{ State: "Running" }], "a new attempt");
        var job = Assert.Single(started.Jobs);
        Assert.Equal((1, null, null), (job.Attempt, job.Error, started.Reason));
        held.SetResult(FakeProvider.Details("How Tides Really Work"));
        var done = await Library.WaitForNote(again);
        Assert.Equal("How Tides Really Work", done.Title);
        Assert.Single(await Library.List());
    }

    [Fact]
    public async Task A_video_added_again_shows_nothing_of_its_failure_even_before_its_event_arrives()
    {
        YouTube.RefusesNext(Private);
        var video = await Library.Submit(Id);
        await Library.WaitForFailed(video);
        await Sql("""
            CREATE FUNCTION refuse() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'away'; END $$;
            CREATE TRIGGER refuse_delivery BEFORE UPDATE ON "OutboxMessages" EXECUTE FUNCTION refuse();
            """);
        YouTube.HoldsNext();

        await Library.Submit(Id);
        var now = await Library.Get(video);

        var job = Assert.Single(now.Jobs);
        Assert.Contains(job.State, (string[])["Waiting", "Running"]);
        Assert.Null(job.Error);
        Assert.NotEqual(Private, now.Reason);
    }

    [Fact]
    public async Task A_failed_video_submitted_many_times_at_once_starts_over_once()
    {
        const int Submissions = 8;
        YouTube.RefusesNext(Private);
        var video = await Library.Submit(Id);
        await Library.WaitForFailed(video);

        var answers = await Task.WhenAll(Enumerable.Range(0, Submissions).Select(_ => Library.TrySubmit(Id)));

        Assert.Single(answers, answer => answer == HttpStatusCode.Created);
        Assert.Equal(Submissions - 1, answers.Count(answer => answer == HttpStatusCode.Conflict));
        await Library.WaitForNote(video);
        Assert.Equal(2, YouTube.Asked.Count);
        Assert.DoesNotContain(Logs.Entries, entry => entry.Level >= LogLevel.Error && entry.Message.Contains("Crashed", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_video_with_a_note_cannot_be_added_again()
    {
        var video = await Library.Submit(Id);
        await Library.WaitForNote(video);

        Assert.Equal(HttpStatusCode.Conflict, await Library.TrySubmit(Id));
        Assert.Single(YouTube.Asked);
    }

    // What a later Job's failure does to the note: here the details Job itself fails after writing it.
    [Fact]
    public async Task Failing_removes_the_note_the_import_made()
    {
        await BreakSavingOfSuccess();
        var video = await Library.Submit(Id);
        var note = $"Videomatic/Videos/Video {Id}.md";
        await Vault.WaitForNote(note);
        // The note is written and its Job's success cannot be saved: as a crash right then would leave it.
        await StopApp();
        await Sql($"""
            UPDATE "Jobs" SET "State" = 'Running', "Attempts" = 3,
                "LeaseToken" = gen_random_uuid(), "LeaseUntil" = now() - interval '1 second'
            """);
        await AllowSavingOfSuccess();

        StartApp();
        var failed = await Library.WaitForFailed(video);

        Assert.Equal("The last attempt stopped without finishing.", failed.Reason);
        Assert.False(Vault.Has(note));
    }

    [Fact]
    public async Task Failing_keeps_a_note_that_was_there_already()
    {
        const string Kept = """
            ---
            videomatic_id: "BaOAjmj1Sdk"
            ---
            My own words.
            """;
        await Vault.Write("Elsewhere/Kept.md", Kept);
        await BreakSavingOfSuccess();
        var video = await Library.Submit(Id);
        await Wait.Until(() => YouTube.Asked.Count > 0, "the details Job to start");
        await StopApp();
        await Sql("""
            UPDATE "Jobs" SET "State" = 'Running', "Attempts" = 3,
                "LeaseToken" = gen_random_uuid(), "LeaseUntil" = now() - interval '1 second'
            """);
        await AllowSavingOfSuccess();

        StartApp();
        await Library.WaitForFailed(video);

        Assert.Equal(Kept, await File.ReadAllTextAsync(Vault.At("Elsewhere/Kept.md"), Cancellation));
        Assert.Empty(Vault.Notes());
    }

    private Task BreakSavingOfSuccess() => Sql("""
        CREATE FUNCTION refuse() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'away'; END $$;
        CREATE TRIGGER refuse_success BEFORE UPDATE ON "Jobs"
            FOR EACH ROW WHEN (NEW."State" = 'Succeeded') EXECUTE FUNCTION refuse();
        """);

    private Task AllowSavingOfSuccess() => Sql("""DROP TRIGGER refuse_success ON "Jobs" """);

    private Task Sql(string sql) => Database.Run(ConnectionString, sql);
}
