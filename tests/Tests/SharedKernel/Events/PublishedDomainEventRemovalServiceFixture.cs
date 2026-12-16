using Microsoft.Extensions.DependencyInjection;

namespace Videomatic.Tests.SharedKernel.Events;

/// <summary>Published events are removed after 7 days.</summary>
public sealed class PublishedDomainEventRemovalServiceFixture(PostgresContainer postgres) : OutboxTest(postgres)
{
    private readonly StoppedClock _clock = new();

    [Fact]
    public async Task Events_published_more_than_7_days_ago_are_removed_when_the_app_starts_and_no_others()
    {
        await InsertPublishedAsync("Older", _clock.Now - Week - Minute);
        await InsertPublishedAsync("Newer", _clock.Now - Week + Minute);
        await InsertGivenUpAsync("GivenUp", _clock.Now - Week - Week);

        await RestartAppAsync();

        await WaitForEventsAsync(saved => saved is [{ Type: "Newer" }, { Type: "GivenUp" }]);
    }

    [Fact]
    public async Task An_event_that_turns_7_days_old_while_the_app_runs_is_removed_within_an_hour()
    {
        await StartAfterRemovingAsync();
        await InsertPublishedAsync("AlmostOld", _clock.Now - Week + TimeSpan.FromMinutes(30));

        _clock.Advance(Hour);

        await WaitForEventsAsync(saved => saved is []);
    }

    [Fact]
    public async Task A_removal_that_fails_is_logged_and_tried_again_an_hour_later()
    {
        await RunSqlAsync(
            """
            CREATE FUNCTION refuse() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE 'refused'; END $$;
            CREATE TRIGGER refuse_removal BEFORE DELETE ON "OutboxMessages" EXECUTE FUNCTION refuse();
            """);
        await InsertPublishedAsync("Older", _clock.Now - Week - Minute);
        await RestartAppAsync();
        await Logs.WaitForAsync(entries => entries.Any(IsFailedRemoval));
        await RunSqlAsync("""DROP TRIGGER refuse_removal ON "OutboxMessages" """);

        _clock.Advance(Hour);

        await WaitForEventsAsync(saved => saved is []);
        Assert.Contains("refused", Logs.Entries.First(IsFailedRemoval).Error);
    }

    protected override void Register(IServiceCollection services) => services.AddSingleton<TimeProvider>(_clock);

    private static readonly TimeSpan Minute = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Hour = TimeSpan.FromHours(1);
    private static readonly TimeSpan Week = TimeSpan.FromDays(7);

    private static bool IsFailedRemoval(RecordedLog entry) =>
        entry.Category.EndsWith(".PublishedDomainEventRemovalService", StringComparison.Ordinal)
        && entry.Level == LogLevel.Error;

    // Waiting for the removal at the start to be over, so that only a later one can remove what comes next.
    private async Task StartAfterRemovingAsync()
    {
        await InsertPublishedAsync("Older", _clock.Now - Week - Minute);
        await RestartAppAsync();
        await WaitForEventsAsync(saved => saved is []);
    }

    // Neither is read again, so what it holds does not matter.
    private Task InsertPublishedAsync(string type, DateTimeOffset published) => RunSqlAsync(
        $$"""
        INSERT INTO "OutboxMessages"
            ("Type", "Data", "Status", "AttemptCount", "ProcessedTimestamp", "CreatedBy", "CreatedOn")
        VALUES ('{{type}}', '{}', 'Succeeded', 0, '{{published:O}}', 'owner', '{{published:O}}')
        """);

    private Task InsertGivenUpAsync(string type, DateTimeOffset saved) => RunSqlAsync(
        $$"""
        INSERT INTO "OutboxMessages" ("Type", "Data", "Status", "AttemptCount", "CreatedBy", "CreatedOn")
        VALUES ('{{type}}', '{}', 'Dead', 3, 'owner', '{{saved:O}}')
        """);
}
