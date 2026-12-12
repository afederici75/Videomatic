using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Videomatic.Domain.Videos;
using Videomatic.Domain.Videos.Enumerations;
using Videomatic.Domain.Videos.Events;
using Videomatic.Domain.Videos.ValueObjects;
using Videomatic.SharedKernel.Behaviors.UnitOfWork;
using Videomatic.SharedKernel.CQRS;

namespace Videomatic.Tests.SharedKernel.Events;

/// <summary>Saved events are published to their handlers.</summary>
public sealed class DomainEventLaneServiceFixture(PostgresContainer postgres) : OutboxTest(postgres)
{
    private readonly StoppedClock _clock = new();

    [Fact]
    public async Task A_submitted_videos_event_reaches_its_handler_and_is_marked_as_published()
    {
        using var client = App.CreateClient(AccessToken);

        var response = await client.PostAsJsonAsync("/videos", new { address = Address }, Cancellation);

        var video = await response.Content.ReadFromJsonAsync<SubmitVideoCommand.Response>(Json.Options, Cancellation);
        var events = await WaitForEventsAsync(saved => saved is [{ Status: "Succeeded" }, { Status: "Succeeded" }]);
        Assert.Equal(new SavedEvent("VideoCreatedEvent", "Succeeded", 0, null, Processed: true), events[0]);
        Assert.Equal([$"Video {video!.Id} (YouTube BaOAjmj1Sdk) was created"], LoggedBy("CreatedHandler"));
    }

    [Fact]
    public async Task A_new_event_is_published_as_soon_as_its_transaction_commits()
    {
        // Each after the one before is published, so that checks alone could not keep up.
        var published = 0;
        foreach (var id in new[] { "BaOAjmj1Sdk", "dQw4w9WgXcQ", "9bZkp7q19f0" })
        {
            using (var transaction = UnitOfWorkTransaction.Begin())
            {
                await AddAsync(Video.Create(new ProviderVideoId(Provider.YouTube, id), _clock));
                // As a command still at work after its save, so that a signal sent too early would be missed.
                await Task.Delay(TimeSpan.FromMilliseconds(300), Cancellation);
                transaction.Complete();
            }

            published++;
            await WaitForEventsAsync(
                saved => saved.Count(e => e.Status == "Succeeded") == published * 2, within: TimeSpan.FromSeconds(2));
        }
    }

    [Fact]
    public async Task An_event_the_database_refuses_to_mark_as_published_is_published_again()
    {
        var id = await AddAsync(NewVideo());
        await WaitForEventsAsync(saved => saved is [{ Status: "Succeeded" }, { Status: "Succeeded" }]);
        await RefuseToMarkAsPublishedAsync();

        await ChangeAsync(id, video => video.JobClaimed(JobKind.Details, _clock));
        var refused = await WaitForEventsAsync(saved => saved is [_, _, { Status: "Failed" }]);
        // What the handler saved went with the mark.
        Assert.Equal(1, await VideoCountAsync());
        await RunSqlAsync("""DROP TRIGGER refuse_published ON "OutboxMessages" """);

        var events = await WaitForEventsAsync(
            saved => saved.Count == 5 && saved.All(e => e.Status == "Succeeded"));
        Assert.Equal((1, false), (refused[2].AttemptCount, refused[2].Processed));
        // The database's own reason, not only that saving failed.
        Assert.Equal("P0001: refused", refused[2].Error);
        Assert.Equal(new SavedEvent("JobClaimedEvent", "Succeeded", 1, null, Processed: true), events[2]);
        Assert.Equal(2, await VideoCountAsync());
    }

    [Fact]
    public async Task An_event_whose_handler_keeps_failing_is_given_up_after_three_attempts()
    {
        var id = await AddAsync(NewVideo());

        await ChangeAsync(id, video => video.Deleting(_clock));

        var events = await WaitForEventsAsync(saved => saved is [_, _, { Status: "Dead" }]);
        Assert.Equal(
            new SavedEvent("VideoDeletingEvent", "Dead", 3, FailingHandler.Reason, Processed: false), events[2]);
        var failures = Logs.Entries
            .Where(entry => entry.Category.EndsWith(".DomainEventLaneService", StringComparison.Ordinal)
                && entry.Level >= LogLevel.Warning)
            .ToList();
        Assert.Equal([LogLevel.Warning, LogLevel.Warning, LogLevel.Error], failures.Select(entry => entry.Level));
        Assert.All(failures, entry => Assert.Contains(FailingHandler.Reason, entry.Error));
    }

    [Fact]
    public async Task A_new_event_is_published_while_a_failed_one_waits_for_the_next_check()
    {
        var id = await AddAsync(NewVideo());
        await ChangeAsync(id, video => video.Deleting(_clock));
        await WaitForEventsAsync(saved => saved is [_, _, { Status: "Failed" }]);

        // Several, each of which wakes the publisher.
        await AddAsync(Video.Create(new ProviderVideoId(Provider.YouTube, "dQw4w9WgXcQ"), _clock));
        await AddAsync(Video.Create(new ProviderVideoId(Provider.YouTube, "9bZkp7q19f0"), _clock));

        var events = await WaitForEventsAsync(
            saved => saved is [_, _, _, { Status: "Succeeded" }, { Status: "Succeeded" }, { Status: "Succeeded" }, { Status: "Succeeded" }],
            within: TimeSpan.FromSeconds(2));
        // The first check after the failure may have come meanwhile, but not the two after it.
        Assert.InRange(events[2].AttemptCount, 1, 2);
    }

    [Fact]
    public async Task Saved_events_that_cannot_be_read_are_given_up_and_the_others_are_published()
    {
        // A name no event has, an event that has since gained a value, and no event at all.
        await RunSqlAsync(
            """
            INSERT INTO "OutboxMessages" ("Type", "Data", "Status", "AttemptCount", "DueOn", "CreatedBy", "CreatedOn")
            VALUES ('VideoRenamedEvent', '{"VideoId":1}', 'Waiting', 0, now(), 'owner', now()),
                   ('VideoCreatedEvent', '{}', 'Waiting', 0, now(), 'owner', now()),
                   ('VideoCreatedEvent', 'null', 'Waiting', 0, now(), 'owner', now())
            """);

        await AddAsync(NewVideo());

        var events = await WaitForEventsAsync(
            saved => saved is [{ Status: "Dead" }, { Status: "Dead" }, { Status: "Dead" }, { Status: "Succeeded" }, { Status: "Succeeded" }]);
        Assert.Contains("VideoRenamedEvent", events[0].Error);
        Assert.Contains("VideoId", events[1].Error);
        Assert.Contains("VideoCreatedEvent", events[2].Error);
    }

    [Fact]
    public async Task An_event_whose_attempt_failed_is_published_once_due_even_if_the_app_restarted_meanwhile()
    {
        await RefuseToMarkAsPublishedAsync();
        await AddAsync(NewVideo());
        await WaitForEventsAsync(saved => saved is [{ Status: "Failed" }, { Status: "Failed" }]);
        await RunSqlAsync("""DROP TRIGGER refuse_published ON "OutboxMessages" """);

        await RestartApp();

        // The delay is part of the row, not of the app that was running.
        await WaitForEventsAsync(saved => saved is [{ Status: "Succeeded" }, { Status: "Succeeded" }], within: TimeSpan.FromSeconds(8));
    }

    protected override void Register(IServiceCollection services)
    {
        services.AddTransient<INotificationHandler<VideoDeletingEvent>, FailingHandler>();
        services.AddTransient<INotificationHandler<JobClaimedEvent>, SubmittingHandler>();
    }

    private const string Address = "https://youtu.be/BaOAjmj1Sdk";

    private Video NewVideo() => Video.Create(new ProviderVideoId(Provider.YouTube, "BaOAjmj1Sdk"), _clock);

    private async Task<int> VideoCountAsync()
    {
        await using var scope = App.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IReadRepository<Video>>().CountAsync(Cancellation);
    }

    private Task RefuseToMarkAsPublishedAsync() => RunSqlAsync(
        """
        CREATE FUNCTION refuse() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE 'refused'; END $$;
        CREATE TRIGGER refuse_published BEFORE UPDATE ON "OutboxMessages"
            FOR EACH ROW WHEN (NEW."Status" = 'Succeeded') EXECUTE FUNCTION refuse();
        """);
}
