using System.Diagnostics;
using System.Text;
using Npgsql;
using Videomatic.Application;

namespace Videomatic.Tests.SharedKernel.Behaviors;

[Collection(AloneCollection.Name)]
public sealed class BehaviorsFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    private const string Address = "https://youtu.be/BaOAjmj1Sdk";

    // What the logging behavior writes about commands. Queries are only logged for debugging.
    private IEnumerable<RecordedLog> Recorded => Logs.Entries.Where(entry =>
        entry.Category.Contains("LoggingBehavior", StringComparison.Ordinal)
        && entry.Level >= LogLevel.Information);

    [Fact]
    public async Task A_command_is_logged_when_it_starts_and_when_it_finishes()
    {
        using var client = App.CreateClient(AccessToken);

        var response = await client.PostAsJsonAsync("/videos", new { address = Address }, Cancellation);

        var video = await response.Content.ReadFromJsonAsync<SubmitVideoResponse>(Cancellation);
        Assert.Collection(
            Recorded,
            started =>
            {
                Assert.Equal(LogLevel.Information, started.Level);
                Assert.Contains("SubmitVideoCommand", started.Message);
            },
            finished =>
            {
                Assert.Equal(LogLevel.Information, finished.Level);
                Assert.Contains("SubmitVideoCommand", finished.Message);
                Assert.Contains(new KeyValuePair<string, object?>("VideoId", video!.Id.Value), finished.Values);
            });
    }

    [Fact]
    public async Task A_command_logs_nothing_of_what_it_was_sent()
    {
        using var client = App.CreateClient(AccessToken);

        await client.PostAsJsonAsync("/videos", new { address = Address + "?si=private" }, Cancellation);
        await client.PostAsJsonAsync("/videos", new { address = "https://example.org/private" }, Cancellation);

        Assert.NotEmpty(Recorded);
        Assert.DoesNotContain(Recorded, entry => entry.Text.Contains("private", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_refused_command_is_logged_as_a_warning()
    {
        using var client = App.CreateClient(AccessToken);

        await client.PostAsJsonAsync("/videos", new { address = "https://example.org/" }, Cancellation);

        var warning = Assert.Single(Recorded, entry => entry.Level == LogLevel.Warning);
        Assert.Contains("SubmitVideoCommand", warning.Message);
        Assert.Contains("Invalid", warning.Message);
    }

    [Theory]
    [InlineData("/videos?video=nonsense", "ListVideosQuery")]
    [InlineData(null, "SubmitVideoCommand")]
    public async Task A_refusal_made_by_exception_is_logged_as_a_warning_not_a_crash(string? query, string request)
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

        var warning = Assert.Single(Logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Contains(request, warning.Message);
        Assert.DoesNotContain(Logs.Entries, entry => entry.Level >= LogLevel.Error);
    }

    [Fact]
    public async Task A_duplicates_span_says_it_was_a_conflict()
    {
        using var client = App.CreateClient(AccessToken);
        await client.PostAsJsonAsync("/videos", new { address = Address }, Cancellation);
        Traces.Clear();

        await client.PostAsJsonAsync("/videos", new { address = Address }, Cancellation);
        await WaitFor(() => Traces.Spans.Any(IsRequest));

        var command = Assert.Single(Traces.Spans, span => span.OperationName == "SubmitVideoCommand");
        Assert.Equal("Conflict", command.GetTagItem("outcome"));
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
        await WaitFor(() => Logs.Entries.Any(entry => entry.Level == LogLevel.Warning));
        Assert.DoesNotContain(Logs.Entries, entry => entry.Level >= LogLevel.Error);
    }

    [Fact]
    public async Task A_crash_is_logged_as_an_error_with_the_whole_exception()
    {
        await using (var database = NpgsqlDataSource.Create(ConnectionString))
        {
            await using var breakIt = database.CreateCommand("""DROP TABLE "Videos" CASCADE """);
            await breakIt.ExecuteNonQueryAsync(Cancellation);
        }

        using var client = App.CreateClient(AccessToken);

        var response = await client.PostAsJsonAsync("/videos", new { address = Address }, Cancellation);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var error = Assert.Single(Recorded, entry => entry.Level == LogLevel.Error);
        Assert.Contains("SubmitVideoCommand", error.Message);
        Assert.Contains("PostgresException", error.Error);
    }

    [Fact]
    public async Task A_submission_is_one_trace_from_the_request_to_the_database()
    {
        using var client = App.CreateClient(AccessToken);
        Traces.Clear();

        await client.PostAsJsonAsync("/videos", new { address = Address }, Cancellation);
        // The request's own span ends a moment after the answer has arrived.
        await WaitFor(() => Traces.Spans.Any(IsRequest));

        var request = Assert.Single(Traces.Spans, IsRequest);
        var command = Assert.Single(Traces.Spans, span => span.OperationName == "SubmitVideoCommand");
        Assert.Equal(request.SpanId, command.ParentSpanId);
        Assert.Contains(Traces.Spans, span => span.Source.Name == "Npgsql" && span.ParentSpanId == command.SpanId);
        // An event handler's work, which starts a trace of its own for now, may have ended too.
        Assert.All(
            Traces.Spans.Where(span => Root(span).Source.Name != ApplicationTelemetry.Name),
            span => Assert.Equal(request.TraceId, span.TraceId));
    }

    [Theory]
    [InlineData("https://youtu.be/BaOAjmj1Sdk", "Created")]
    [InlineData("https://example.org/", "Invalid")]
    public async Task A_commands_span_says_how_it_ended(string address, string outcome)
    {
        using var client = App.CreateClient(AccessToken);
        Traces.Clear();

        await client.PostAsJsonAsync("/videos", new { address }, Cancellation);
        await WaitFor(() => Traces.Spans.Any(IsRequest));

        var command = Assert.Single(Traces.Spans, span => span.OperationName == "SubmitVideoCommand");
        Assert.Equal(outcome, command.GetTagItem("outcome"));
    }

    [Theory]
    [InlineData("/videos")]
    [InlineData("/health")]
    public async Task Reading_leaves_no_trace(string path)
    {
        using var client = App.CreateClient(AccessToken);
        Traces.Clear();

        var response = await client.GetAsync(path, Cancellation);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(Traces.Spans);
    }

    [Fact]
    public async Task A_query_is_logged_only_for_debugging()
    {
        using var client = App.CreateClient(AccessToken);

        await client.GetAsync("/videos", Cancellation);

        var entries = Logs.Entries
            .Where(entry => entry.Message.Contains("ListVideosQuery", StringComparison.Ordinal)
                && entry.Category.Contains("LoggingBehavior", StringComparison.Ordinal))
            .ToList();
        Assert.NotEmpty(entries);
        Assert.All(entries, entry => Assert.Equal(LogLevel.Debug, entry.Level));
    }

    private static bool IsRequest(Activity span) =>
        span.ParentId is null && span.Source.Name == "Microsoft.AspNetCore";

    private static Activity Root(Activity span) => span.Parent is { } parent ? Root(parent) : span;

    private static async Task WaitFor(Func<bool> condition)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        limit.CancelAfter(TimeSpan.FromSeconds(5));
        while (!condition())
        {
            await Task.Delay(TimeSpan.FromMilliseconds(20), limit.Token);
        }
    }
}
