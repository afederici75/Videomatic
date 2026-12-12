using System.Diagnostics;

namespace Videomatic.Tests.SharedKernel.Events;

/// <summary>Publishing an event carries on the trace the event was saved in.</summary>
[Collection(AloneCollection.Name)]
public sealed class PublishingTraceFixture(PostgresContainer postgres) : OutboxTest(postgres)
{
    [Fact]
    public async Task Each_attempt_has_a_span_of_its_own_and_a_failed_one_says_why()
    {
        await RunSqlAsync(
            """
            CREATE FUNCTION refuse() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE 'refused'; END $$;
            CREATE TRIGGER refuse_published BEFORE UPDATE ON "OutboxMessages"
                FOR EACH ROW WHEN (NEW."Status" = 'Succeeded') EXECUTE FUNCTION refuse();
            """);
        using var client = App.CreateClient(AccessToken);
        Traces.Clear();

        await client.PostAsJsonAsync("/videos", new { address = "https://youtu.be/BaOAjmj1Sdk" }, Cancellation);
        await WaitForEventsAsync(saved => saved is [{ Status: "Failed" }, { Status: "Failed" }]);
        await RunSqlAsync("""DROP TRIGGER refuse_published ON "OutboxMessages" """);
        await WaitForEventsAsync(saved => saved is [{ Status: "Succeeded" }, { Status: "Succeeded" }]);
        // The span ends a moment after the event is saved as published.
        await Traces.WaitForAsync(spans => spans.Any(span => IsPublishing(span) && span.Status != ActivityStatusCode.Error));

        var command = Assert.Single(Traces.Spans, span => span.OperationName == "SubmitVideoCommand");
        var attempts = Traces.Spans.Where(IsPublishing).OrderBy(span => span.StartTimeUtc).ToList();
        Assert.All(attempts, attempt => Assert.Equal(command.SpanId, attempt.ParentSpanId));
        // The checks may have come more than once before the database allowed it.
        var failed = attempts[0];
        Assert.Equal(ActivityStatusCode.Error, failed.Status);
        Assert.Contains(
            failed.Events,
            happened => happened.Tags.Any(tag => tag.Value?.ToString()?.Contains("refused") == true));
        // Saving that it failed is part of the attempt, after the mark that was refused.
        Assert.True(Traces.Spans.Count(span => span.Source.Name == "Npgsql" && span.ParentSpanId == failed.SpanId) >= 2);
        Assert.NotEqual(ActivityStatusCode.Error, attempts[^1].Status);
    }

    private static bool IsPublishing(Activity span) => span.OperationName == "Publish VideoCreatedEvent";
}
