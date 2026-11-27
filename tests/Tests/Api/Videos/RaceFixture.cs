using Npgsql;

namespace Videomatic.Tests.Api.Videos;

public sealed class RaceFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    [Fact]
    public async Task A_video_saved_by_another_while_being_submitted_is_refused()
    {
        using var client = App.CreateClient(AccessToken);
        await client.GetAsync("/videos", Cancellation);
        await using var database = NpgsqlDataSource.Create(ConnectionString);
        await using var other = await database.OpenConnectionAsync(Cancellation);
        await using var transaction = await other.BeginTransactionAsync(Cancellation);
        await using (var insert = new NpgsqlCommand(
            """
            INSERT INTO "Videos"
                ("Address", "State", "ProviderVideoId_Provider", "ProviderVideoId_Value", "CreatedBy", "CreatedOn")
            VALUES ('https://www.youtube.com/watch?v=BaOAjmj1Sdk', 'Importing', 'YouTube', 'BaOAjmj1Sdk', 'other', now())
            """,
            other,
            transaction))
        {
            await insert.ExecuteNonQueryAsync(Cancellation);
        }

        // Not yet committed, so the app cannot see it, and its own save has to wait for this one.
        var submit = client.PostAsJsonAsync("/videos", new { address = "https://youtu.be/BaOAjmj1Sdk" }, Cancellation);
        await WaitForSomeoneToBeBlocked(database);
        await transaction.CommitAsync(Cancellation);
        var response = await submit;

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.DoesNotContain(Logs.Entries, entry => entry.Level >= LogLevel.Error);
    }

    private static async Task WaitForSomeoneToBeBlocked(NpgsqlDataSource database)
    {
        await using var blocked = database.CreateCommand(
            "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'");
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(Cancellation);
        limit.CancelAfter(TimeSpan.FromSeconds(10));
        while ((long)(await blocked.ExecuteScalarAsync(limit.Token))! == 0)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(20), limit.Token);
        }
    }
}
