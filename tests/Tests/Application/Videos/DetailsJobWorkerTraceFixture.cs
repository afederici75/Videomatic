using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Videomatic.Domain.Videos;
using Videomatic.Domain.Videos.Enumerations;
using Videomatic.Domain.Videos.ValueObjects;

namespace Videomatic.Tests.Application.Videos;

[Collection(AloneCollection.Name)]
public sealed class DetailsJobWorkerTraceFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    private const string Note = "Videomatic/Videos/BaOAjmj1Sdk.md";

    private readonly StoppedClock _clock = new();

    protected override bool RunsJobs => true;

    [Fact]
    public async Task A_submission_its_job_and_their_events_share_one_trace()
    {
        Traces.Clear();

        await SubmitAsync();
        await WaitForSpansAsync(spans => spans.Any(span => span.OperationName == "Publish VideoDetailsFetchedEvent")
            && spans.Any(span => span.OperationName == "Details Job"));

        var submission = Span("SubmitVideoCommand");
        var job = Span("Details Job");
        var command = Span("FetchDetailsCommand");
        Assert.Equal((submission.TraceId, submission.SpanId), (job.TraceId, job.ParentSpanId));
        Assert.Equal(job.SpanId, command.ParentSpanId);
        Assert.Equal(1, command.GetTagItem("videomatic.video.id"));
        Assert.Equal(job.SpanId, Span("Publish JobClaimedEvent").ParentSpanId);
        Assert.Equal(command.SpanId, Span("Publish VideoDetailsFetchedEvent").ParentSpanId);
        Assert.All(
            Traces.Spans.Where(span => span.OperationName.StartsWith("Publish ", StringComparison.Ordinal)),
            span => Assert.Equal(submission.TraceId, span.TraceId));
        Assert.DoesNotContain(Logs.Entries, entry => entry.Level >= LogLevel.Warning);
    }

    [Fact]
    public async Task Each_attempt_has_a_span_of_its_own_and_a_failed_one_says_why()
    {
        // A file where the note would go, which is never written over.
        Directory.CreateDirectory(Vault.At("Videomatic/Videos"));
        await File.WriteAllTextAsync(Vault.At(Note), "Mine", Cancellation);
        Traces.Clear();

        await SubmitAsync();
        await WaitForSpansAsync(spans => spans.Any(span => span.OperationName == "Publish JobAttemptFailedEvent")
            && spans.Any(span => span.OperationName == "Details Job"));
        File.Delete(Vault.At(Note));
        _clock.Advance(TimeSpan.FromMinutes(1));
        await WaitForSpansAsync(spans => spans.Count(span => span.OperationName == "Details Job") == 2
            && spans.Any(span => span.OperationName == "Publish VideoDetailsFetchedEvent"));

        var submission = Span("SubmitVideoCommand");
        var attempts = Traces.Spans.Where(span => span.OperationName == "Details Job")
            .OrderBy(span => span.GetTagItem("videomatic.job.attempt"))
            .ToList();
        Assert.Equal([1, 2], attempts.Select(span => span.GetTagItem("videomatic.job.attempt")));
        Assert.All(attempts, attempt =>
        {
            Assert.Equal((submission.TraceId, submission.SpanId), (attempt.TraceId, attempt.ParentSpanId));
            Assert.Equal(1, attempt.GetTagItem("videomatic.video.id"));
            Assert.Equal(1, attempt.GetTagItem("videomatic.job.id"));
            Assert.Equal("BaOAjmj1Sdk", attempt.GetTagItem("videomatic.video.provider_id"));
        });
        Assert.Equal(ActivityStatusCode.Error, attempts[0].Status);
        Assert.Contains("already exists", attempts[0].StatusDescription);
        Assert.NotEqual(ActivityStatusCode.Error, attempts[1].Status);
        // Recording that it failed is part of the attempt.
        Assert.Equal(attempts[0].SpanId, Span("Publish JobAttemptFailedEvent").ParentSpanId);
    }

    [Fact]
    public async Task A_job_saved_without_a_trace_runs_in_a_new_one_and_a_warning_says_so()
    {
        Traces.Clear();

        // Saved here, outside any span.
        var id = await AddAsync(Video.Create(new ProviderVideoId(Provider.YouTube, "BaOAjmj1Sdk"), _clock));
        await WaitForSpansAsync(spans => spans.Any(span => span.OperationName == "Publish VideoDetailsFetchedEvent")
            && spans.Any(span => span.OperationName == "Details Job"));

        var job = Span("Details Job");
        Assert.Equal(default, job.ParentSpanId);
        Assert.Equal((job.TraceId, job.SpanId), (Span("FetchDetailsCommand").TraceId, Span("FetchDetailsCommand").ParentSpanId));
        var warning = Assert.Single(Logs.Entries, entry => entry.Level >= LogLevel.Warning);
        Assert.Equal(
            $"Job 1 of Video {id} (YouTube BaOAjmj1Sdk) has no saved trace, so attempt 1 starts a new one",
            warning.Message);
        Assert.Equal(LogLevel.Warning, warning.Level);
    }

    [Fact]
    public async Task A_claim_that_cannot_be_saved_has_a_span_that_says_what_it_was_for()
    {
        await using (var database = NpgsqlDataSource.Create(ConnectionString))
        {
            await using var refuse = database.CreateCommand(
                """
                CREATE FUNCTION refuse() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE 'refused'; END $$;
                CREATE TRIGGER refuse_claim BEFORE UPDATE ON "Jobs"
                    FOR EACH ROW WHEN (NEW."State" = 'Running') EXECUTE FUNCTION refuse();
                """);
            await refuse.ExecuteNonQueryAsync(Cancellation);
        }

        Traces.Clear();

        await SubmitAsync();
        await WaitForSpansAsync(spans => spans.Any(span => span.OperationName == "Details Job"));

        var attempt = Traces.Spans.First(span => span.OperationName == "Details Job");
        Assert.Equal(
            [1, "youtube", "BaOAjmj1Sdk", 1, "Details", 1],
            new[]
            {
                "videomatic.video.id", "videomatic.video.provider", "videomatic.video.provider_id",
                "videomatic.job.id", "videomatic.job.kind", "videomatic.job.attempt",
            }.Select(attempt.GetTagItem));
    }

    [Fact]
    public async Task Looking_for_a_job_leaves_no_trace()
    {
        Traces.Clear();

        for (var second = 0; second < 5; second++)
        {
            _clock.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(TimeSpan.FromMilliseconds(100), Cancellation);
        }

        Assert.Empty(Traces.Spans);
    }

    protected override void Register(IServiceCollection services) => services.AddSingleton<TimeProvider>(_clock);

    private Activity Span(string name) => Assert.Single(Traces.Spans, span => span.OperationName == name);

    private async Task SubmitAsync()
    {
        using var client = App.CreateClient(AccessToken);
        var response = await client.PostAsJsonAsync(
            "/videos", new { address = "https://youtu.be/BaOAjmj1Sdk" }, Cancellation);
        response.EnsureSuccessStatusCode();
    }

    private async Task WaitForSpansAsync(Func<IReadOnlyCollection<Activity>, bool> condition)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        limit.CancelAfter(TimeSpan.FromSeconds(10));
        while (!condition(Traces.Spans))
        {
            await Task.Delay(TimeSpan.FromMilliseconds(50), limit.Token);
            // The worker waits by this clock, so it looks again only as the clock moves.
            _clock.Advance(TimeSpan.FromMilliseconds(100));
        }
    }
}
