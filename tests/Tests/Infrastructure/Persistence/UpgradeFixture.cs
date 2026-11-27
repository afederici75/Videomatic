using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using Videomatic.Infrastructure.Persistence;

namespace Videomatic.Tests.Infrastructure.Persistence;

/// <summary>A database kept from an earlier build is brought up to date.</summary>
public sealed class UpgradeFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    [Fact]
    public async Task A_video_added_before_there_were_jobs_is_imported()
    {
        await StopApp();
        await Database.Run(ConnectionString, """DROP SCHEMA public CASCADE; CREATE SCHEMA public""");
        await using (var source = NpgsqlDataSource.Create(ConnectionString))
        {
            await using var database = new VideomaticDbContext(
                new DbContextOptionsBuilder<VideomaticDbContext>().UseNpgsql(source).Options);
            await database.GetService<IMigrator>().MigrateAsync("AddVideos", Cancellation);
        }

        await Database.Run(ConnectionString, """
            INSERT INTO "Videos"
                ("Address", "State", "ProviderVideoId_Provider", "ProviderVideoId_Value", "CreatedBy", "CreatedOn")
            VALUES ('https://www.youtube.com/watch?v=BaOAjmj1Sdk', 'Importing', 'YouTube', 'BaOAjmj1Sdk', 'owner', now())
            """);

        StartApp();

        await Vault.WaitForNote("Videomatic/Videos/Video BaOAjmj1Sdk.md");
    }
}
