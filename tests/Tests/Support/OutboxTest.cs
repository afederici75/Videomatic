using Npgsql;

namespace Videomatic.Tests.Support;

/// <summary>
/// A test that watches the saved events, whose table says what only the app's publisher reads.
/// </summary>
public abstract class OutboxTest(PostgresContainer postgres) : ApiTest(postgres)
{
    // Longer than three tries, a check apart, take.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(20);

    protected async Task RunSqlAsync(string sql)
    {
        await using var database = Untraced();
        await using var command = database.CreateCommand(sql);
        await command.ExecuteNonQueryAsync(Cancellation);
    }

    protected async Task<IReadOnlyList<SavedEvent>> SavedEventsAsync()
    {
        await using var database = Untraced();
        await using var command = database.CreateCommand(
            """
            SELECT "Type", "Status", "AttemptCount", "Error", "ProcessedTimestamp" IS NOT NULL
            FROM "OutboxMessages" ORDER BY "Id"
            """);
        await using var rows = await command.ExecuteReaderAsync(Cancellation);
        var events = new List<SavedEvent>();
        while (await rows.ReadAsync(Cancellation))
        {
            events.Add(new SavedEvent(
                rows.GetString(0),
                rows.GetString(1),
                rows.GetInt32(2),
                rows.IsDBNull(3) ? null : rows.GetString(3),
                rows.GetBoolean(4)));
        }

        return events;
    }

    /// <summary>Waits until the saved events are as asked, and returns them as they then are.</summary>
    protected async Task<IReadOnlyList<SavedEvent>> WaitForEventsAsync(
        Func<IReadOnlyList<SavedEvent>, bool> condition, TimeSpan? within = null)
    {
        var limit = within ?? Patience;
        var started = TimeProvider.System.GetTimestamp();
        while (true)
        {
            var events = await SavedEventsAsync();
            if (condition(events))
            {
                return events;
            }

            Assert.True(
                TimeProvider.System.GetElapsedTime(started) < limit,
                $"Not within {limit}: {string.Join("; ", events)}");
            await Task.Delay(TimeSpan.FromMilliseconds(50), Cancellation);
        }
    }

    // The test's own queries would otherwise be among the app's spans, which share the process.
    private NpgsqlDataSource Untraced()
    {
        var builder = new NpgsqlDataSourceBuilder(ConnectionString);
        builder.ConfigureTracing(tracing => tracing
            .EnablePhysicalOpenTracing(false)
            .ConfigureCommandFilter(_ => false));
        return builder.Build();
    }

    /// <summary>The messages a handler logged, by its class's name.</summary>
    protected IReadOnlyList<string> LoggedBy(string handler) =>
    [
        .. Logs.Entries
            .Where(entry => entry.Category.EndsWith($".{handler}", StringComparison.Ordinal))
            .Select(entry => entry.Message),
    ];
}
