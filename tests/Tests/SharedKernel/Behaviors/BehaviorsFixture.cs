using System.Diagnostics;
using System.Text;
using Npgsql;

namespace Videomatic.Tests.SharedKernel.Behaviors;

[Collection(AloneCollection.Name)]
public sealed class BehaviorsFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    private const string Address = "https://youtu.be/BaOAjmj1Sdk";

    [Theory]
    [InlineData("/videos?video=nonsense")]
    [InlineData(null)]
    public async Task A_refusal_made_by_exception_is_not_logged_as_a_crash(string? query)
    {
        using var client = App.CreateClient(AccessToken);
        if (query is null)
        {
            await client.PostAsJsonAsync("/videos", new { address = Address }, Cancellation);
            await client.PostAsJsonAsync("/videos", new { address = Address }, Cancellation);
        }
        else
        {
            await client.GetAsync(query, Cancellation);
        }

        Assert.DoesNotContain(Logs.Entries, entry => entry.Level >= LogLevel.Error);
    }

    [Theory]
    [InlineData("{ not json", "application/json")]
    [InlineData("https://youtu.be/BaOAjmj1Sdk", "text/plain")]
    public async Task A_request_that_cannot_be_read_is_logged_as_a_warning_not_a_crash(string body, string type)
    {
        using var client = App.CreateClient(AccessToken);
        using var content = new StringContent(body, Encoding.UTF8, type);

        var response = await client.PostAsync("/videos", content, Cancellation);

        Assert.InRange((int)response.StatusCode, 400, 499);
        await Logs.WaitForAsync(entries => entries.Any(entry => entry.Level == LogLevel.Warning));
        Assert.DoesNotContain(Logs.Entries, entry => entry.Level >= LogLevel.Error);
    }

    [Fact]
    public async Task A_crash_leaves_the_whole_exception_on_the_span()
    {
        await using (var database = NpgsqlDataSource.Create(ConnectionString))
        {
            await using var breakIt = database.CreateCommand("""DROP TABLE "Videos" CASCADE """);
            await breakIt.ExecuteNonQueryAsync(Cancellation);
        }

        using var client = App.CreateClient(AccessToken);
        Traces.Clear();

        var response = await client.PostAsJsonAsync("/videos", new { address = Address }, Cancellation);
        await Traces.WaitForAsync(spans => spans.Any(IsRequest));

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var command = Assert.Single(Traces.Spans, span => span.OperationName == "SubmitVideoCommand");
        Assert.Equal(ActivityStatusCode.Error, command.Status);
        var exception = Assert.Single(command.Events, happened => happened.Name == "exception");
        Assert.Contains(exception.Tags, tag => tag.Value?.ToString()?.Contains("PostgresException") == true);
    }

    [Fact]
    public async Task A_submission_is_one_trace_from_the_request_to_the_handler()
    {
        using var client = App.CreateClient(AccessToken);
        Traces.Clear();

        await client.PostAsJsonAsync("/videos", new { address = Address }, Cancellation);
        // The request's own span ends a moment after the answer has arrived, and the event is published after
        // that or before.
        await Traces.WaitForAsync(spans => spans.Any(IsRequest) && spans.Any(IsPublishing));

        var request = Assert.Single(Traces.Spans, IsRequest);
        var command = Assert.Single(Traces.Spans, span => span.OperationName == "SubmitVideoCommand");
        var publishing = Assert.Single(Traces.Spans, IsPublishing);
        var handler = Assert.Single(Traces.Spans, span => span.OperationName == "ImportStartedHandler");
        Assert.Equal(request.SpanId, command.ParentSpanId);
        Assert.Equal(command.SpanId, publishing.ParentSpanId);
        Assert.Equal(publishing.SpanId, handler.ParentSpanId);
        Assert.Contains(Traces.Spans, span => span.Source.Name == "Npgsql" && span.ParentSpanId == command.SpanId);
        // Marking the event as published.
        Assert.Contains(Traces.Spans, span => span.Source.Name == "Npgsql" && span.ParentSpanId == publishing.SpanId);
        Assert.All(Traces.Spans, span => Assert.Equal(request.TraceId, span.TraceId));
    }

    [Fact]
    public async Task A_commands_span_says_who_sent_it()
    {
        using var client = App.CreateClient(AccessToken);
        Traces.Clear();

        await client.PostAsJsonAsync("/videos", new { address = Address }, Cancellation);
        await Traces.WaitForAsync(spans => spans.Any(IsRequest));

        var command = Assert.Single(Traces.Spans, span => span.OperationName == "SubmitVideoCommand");
        Assert.Equal("owner", command.GetTagItem("user.name"));
    }

    [Theory]
    [InlineData("https://youtu.be/BaOAjmj1Sdk", "Created")]
    [InlineData("https://example.org/", "Invalid")]
    public async Task A_commands_span_says_how_it_ended(string address, string outcome)
    {
        using var client = App.CreateClient(AccessToken);
        Traces.Clear();

        await client.PostAsJsonAsync("/videos", new { address }, Cancellation);
        await Traces.WaitForAsync(spans => spans.Any(IsRequest));

        var command = Assert.Single(Traces.Spans, span => span.OperationName == "SubmitVideoCommand");
        Assert.Equal(outcome, command.GetTagItem("outcome"));
    }

    [Fact]
    public async Task A_read_is_traced()
    {
        using var client = App.CreateClient(AccessToken);
        Traces.Clear();

        await client.GetAsync("/videos", Cancellation);

        await Traces.WaitForAsync(spans => spans.Any(IsRequest));
    }

    [Fact]
    public async Task A_health_check_leaves_no_trace()
    {
        using var client = App.CreateClient(AccessToken);
        Traces.Clear();

        var response = await client.GetAsync("/health", Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(Traces.Spans);
    }

    private static bool IsRequest(Activity span) =>
        span.ParentId is null && span.Source.Name == "Microsoft.AspNetCore";

    private static bool IsPublishing(Activity span) => span.OperationName == "Publish VideoImportStartedEvent";
}
