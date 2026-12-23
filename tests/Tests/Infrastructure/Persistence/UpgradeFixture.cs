using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Videomatic.Domain.Videos;
using Videomatic.Domain.Videos.Enumerations;
using Videomatic.Domain.Videos.ValueObjects;
using Videomatic.Infrastructure.Persistence;
using Videomatic.SharedKernel.CQRS;

namespace Videomatic.Tests.Infrastructure.Persistence;

/// <summary>A database kept from an earlier build is brought up to date.</summary>
public sealed class UpgradeFixture(PostgresContainer postgres)
{
    private readonly PostgresContainer _postgres = postgres ?? throw new ArgumentNullException(nameof(postgres));

    [Fact]
    public async Task A_video_saved_by_an_earlier_build_is_listed_as_submitted()
    {
        var cancellation = TestContext.Current.CancellationToken;
        var connectionString = _postgres.NewDatabaseConnectionString();
        var options = new DbContextOptionsBuilder<VideomaticDbContext>().UseNpgsql(connectionString).Options;
        await using (var database = new VideomaticDbContext(options))
        {
            await database.GetService<IMigrator>().MigrateAsync("20261127162524_AddVideos", cancellation);
            await database.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO "Videos"
                    ("Address", "State", "ProviderVideoId_Provider", "ProviderVideoId_Value", "CreatedBy", "CreatedOn")
                VALUES ('https://www.youtube.com/watch?v=BaOAjmj1Sdk', 'Importing', 'YouTube', 'BaOAjmj1Sdk', 'owner', now())
                """,
                cancellation);
        }

        using var vault = new TestVault();
        await using var app = RunningApp.Start(connectionString, "token", vault.Path, new RecordedLogs(), new RecordedTraces());
        using var client = app.CreateClient("token");

        var video = Assert.Single(
            (await client.GetFromJsonAsync<ListVideosQuery.Response>("/videos", cancellation))!.Items);

        Assert.Equal(
            ("BaOAjmj1Sdk", "https://www.youtube.com/watch?v=BaOAjmj1Sdk", "Submitted"),
            (video.ProviderVideoId, video.Address, video.State));
    }

    [Fact]
    public async Task A_video_saved_before_details_were_kept_is_listed_with_no_title()
    {
        var cancellation = TestContext.Current.CancellationToken;
        var connectionString = _postgres.NewDatabaseConnectionString();
        var options = new DbContextOptionsBuilder<VideomaticDbContext>().UseNpgsql(connectionString).Options;
        await using (var database = new VideomaticDbContext(options))
        {
            await database.GetService<IMigrator>().MigrateAsync("20261212003436_AddOutboxQueue", cancellation);
            await database.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO "Videos"
                    ("State", "ProviderVideoId_Provider", "ProviderVideoId_Value", "NoteLocation_Value", "CreatedBy", "CreatedOn")
                VALUES ('DetailsFetched', 'YouTube', 'BaOAjmj1Sdk', 'Videomatic/Videos/Tides.md', 'owner', now())
                """,
                cancellation);
        }

        using var vault = new TestVault();
        await using var app = RunningApp.Start(connectionString, "token", vault.Path, new RecordedLogs(), new RecordedTraces());
        using var client = app.CreateClient("token");

        var video = Assert.Single(
            (await client.GetFromJsonAsync<ListVideosQuery.Response>("/videos", cancellation))!.Items);

        Assert.Equal(("BaOAjmj1Sdk", "DetailsFetched", null), (video.ProviderVideoId, video.State, video.Title));
    }

    [Fact]
    public async Task A_video_added_by_an_earlier_build_gets_its_three_import_jobs()
    {
        var cancellation = TestContext.Current.CancellationToken;
        var connectionString = _postgres.NewDatabaseConnectionString();
        var options = new DbContextOptionsBuilder<VideomaticDbContext>().UseNpgsql(connectionString).Options;
        await using (var database = new VideomaticDbContext(options))
        {
            await database.GetService<IMigrator>()
                .MigrateAsync("20261129142444_AddVideoNoteLocationAndFailureReason", cancellation);
            await database.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO "Videos"
                    ("State", "ProviderVideoId_Provider", "ProviderVideoId_Value", "CreatedBy", "CreatedOn")
                VALUES ('Submitted', 'YouTube', 'BaOAjmj1Sdk', 'owner', now()),
                       ('Submitted', 'YouTube', 'dQw4w9WgXcQ', 'owner', now())
                """,
                cancellation);
        }

        using var vault = new TestVault();
        await using var app = RunningApp.Start(connectionString, "token", vault.Path, new RecordedLogs(), new RecordedTraces());
        await using var scope = app.Services.CreateAsyncScope();
        var videos = scope.ServiceProvider.GetRequiredService<IRepository<Video>>();

        var added = await videos.ListAsync(cancellation);

        Assert.Equal(2, added.Count);
        Assert.All(added, video =>
        {
            Assert.Equal(
                [
                    (JobKind.Details, JobState.Waiting, 0, "owner"),
                    (JobKind.Download, JobState.Waiting, 0, "owner"),
                    (JobKind.Transcription, JobState.Waiting, 0, "owner"),
                ],
                video.Jobs.OrderBy(job => job.Kind)
                    .Select(job => (job.Kind, job.State, job.Attempts, job.CreatedBy)));
            Assert.All(video.Jobs, job => Assert.Equal(new JobProgress(0, "Waiting"), job.Progress));
        });
        // Due at once.
        added[0].JobClaimed(JobKind.Details, TimeProvider.System);
        await videos.UpdateAsync(added[0], cancellation);
    }

    [Fact]
    public async Task An_event_still_waiting_from_an_earlier_build_is_published()
    {
        var cancellation = TestContext.Current.CancellationToken;
        var connectionString = _postgres.NewDatabaseConnectionString();
        var options = new DbContextOptionsBuilder<VideomaticDbContext>().UseNpgsql(connectionString).Options;
        await using (var database = new VideomaticDbContext(options))
        {
            await database.GetService<IMigrator>().MigrateAsync("20261129214354_AddOutbox", cancellation);
            // The braces are doubled for EF, which reads single ones as places for values.
            await database.Database.ExecuteSqlRawAsync(
                """
                INSERT INTO "OutboxMessages" ("Type", "Data", "CreatedBy", "CreatedOn")
                VALUES ('VideoImportStartedEvent',
                    '{{"VideoId":7,"ProviderVideoId":{{"Provider":"YouTube","Value":"BaOAjmj1Sdk"}}}}', 'owner', now())
                """,
                cancellation);
        }

        using var vault = new TestVault();
        using var audio = new TemporaryFolder();
        var logs = new RecordedLogs();
        var traces = new RecordedTraces();
        await using var app = RunningApp.Start(connectionString, "token", vault.Path, logs, traces);
        await using var worker = await RunningWorker.StartAsync(connectionString, vault.Path, audio.Path, logs, traces);

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        limit.CancelAfter(TimeSpan.FromSeconds(10));
        while (!logs.Entries.Any(entry => entry.Message == "The Import of Video 7 (YouTube BaOAjmj1Sdk) started"))
        {
            await Task.Delay(TimeSpan.FromMilliseconds(50), limit.Token);
        }
    }
}
