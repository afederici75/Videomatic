using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using Npgsql;
using Videomatic.Tests.Support;

namespace Videomatic.Tests.Api;

[Collection(AloneCollection.Name)]
public sealed class TelemetryFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    private const string Address = "https://youtu.be/BaOAjmj1Sdk";

    // Starting the app records an operation of its own, which these tests are not about.
    private IEnumerable<RecordedLog> Recorded => Logs.Entries.Where(entry =>
        entry.Category.EndsWith("OperationRecorder", StringComparison.Ordinal)
        && !entry.Message.Contains("MigrateDatabase", StringComparison.Ordinal));

    [Fact]
    public async Task A_command_is_logged_when_it_starts_and_when_it_finishes()
    {
        using var client = App.CreateClient(AccessToken);

        var response = await client.PostAsJsonAsync("/videos", new { address = Address }, Cancellation);

        var video = await response.Content.ReadFromJsonAsync<ReceivedVideo>(Cancellation);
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
                Assert.Contains(new KeyValuePair<string, object?>("VideoId", video!.Id), finished.Values);
                Assert.Contains(
                    new KeyValuePair<string, object?>("ProviderVideoId", "youtube:BaOAjmj1Sdk"), finished.Values);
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

    [Fact]
    public async Task A_crash_is_logged_as_an_error_with_the_whole_exception()
    {
        await using (var database = NpgsqlDataSource.Create(ConnectionString))
        {
            await using var breakIt = database.CreateCommand("""DROP TABLE "Videos" """);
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
        // The request's own step ends a moment after the answer has arrived.
        await WaitFor(() => Traces.Steps.Any(step => step.ParentId is null));

        var request = Assert.Single(Traces.Steps, step => step.ParentId is null);
        var command = Assert.Single(Traces.Steps, step => step.OperationName == "SubmitVideoCommand");
        Assert.Equal(request.SpanId, command.ParentSpanId);
        Assert.Contains(Traces.Steps, step => step.Source.Name == "Npgsql" && step.ParentSpanId == command.SpanId);
        Assert.All(Traces.Steps, step => Assert.Equal(request.TraceId, step.TraceId));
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
        Assert.Empty(Traces.Steps);
    }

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
