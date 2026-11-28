using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Videomatic.Infrastructure.Configuration;
using Videomatic.Infrastructure.Persistence;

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

        using var config = new TemporaryFolder();
        await using var app = RunningApp.Start(connectionString, config, new RecordedLogs(), new RecordedTraces());
        using var client = app.CreateClient(
            (await File.ReadAllTextAsync(Path.Combine(config.Path, ConfigFolder.AccessTokenFileName), cancellation))
                .Trim());

        var video = Assert.Single(
            (await client.GetFromJsonAsync<VideoListItem[]>("/videos", cancellation))!);

        Assert.Equal(
            ("BaOAjmj1Sdk", "https://www.youtube.com/watch?v=BaOAjmj1Sdk", "Submitted"),
            (video.ProviderVideoId, video.Address, video.State));
    }
}
