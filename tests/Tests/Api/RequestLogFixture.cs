namespace Videomatic.Tests.Api;

public sealed class RequestLogFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    [Fact]
    public async Task A_request_is_logged_with_its_status()
    {
        using var client = App.CreateClient(AccessToken);

        await client.GetAsync("/videos", Cancellation);

        await Logs.WaitForAsync(entries => entries.Any(entry =>
            entry.Level == LogLevel.Information && entry.Message.StartsWith("GET /videos responded 200 in ")));
    }

    [Fact]
    public async Task A_health_check_is_not_logged()
    {
        using var client = App.CreateClient(AccessToken);

        await client.GetAsync("/health", Cancellation);
        // Logged after the health check would have been, so its line shows there was time for both.
        await client.GetAsync("/videos", Cancellation);

        await Logs.WaitForAsync(entries => entries.Any(entry => entry.Message.StartsWith("GET /videos responded ")));
        Assert.DoesNotContain(Logs.Entries, entry => entry.Message.StartsWith("GET /health responded "));
    }
}
