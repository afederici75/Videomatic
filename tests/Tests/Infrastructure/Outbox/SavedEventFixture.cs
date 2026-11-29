using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Videomatic.Domain.Videos;
using Videomatic.Domain.Videos.Enumerations;
using Videomatic.Domain.Videos.ValueObjects;
using Videomatic.SharedKernel;
using Videomatic.SharedKernel.CQRS;

namespace Videomatic.Tests.Infrastructure.Outbox;

/// <summary>The events a change raised are in the database with it, for the app to publish.</summary>
public sealed class SavedEventFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    private static readonly ProviderVideoId ProviderId = new(Provider.YouTube, "BaOAjmj1Sdk");

    private readonly StoppedClock _clock = new();

    [Fact]
    public async Task A_new_videos_event_is_saved_with_the_id_the_database_gave()
    {
        var id = await AddAsync(Video.Create(ProviderId, _clock));

        Assert.Equal([("VideoCreatedEvent", $$"""{"VideoId":{{id.Value}}}""")], await SavedEventsAsync());
    }

    [Fact]
    public async Task A_deleted_videos_event_is_saved_with_which_video_it_was_and_where_its_note_was()
    {
        var id = await AddAsync(Video.Create(ProviderId, _clock));
        await ChangeAsync(id, video =>
        {
            video.JobClaimed(JobKind.Details, _clock);
            video.DetailsFetched(new NoteLocation("Videomatic/Videos/Tides.md"), _clock);
            video.Deleting(_clock);
        });

        await ChangeAsync(id, video =>
        {
            video.JobClaimed(JobKind.Delete, _clock);
            video.Deleted();
        });

        var deleted = (await SavedEventsAsync()).Single(saved => saved.Type == "VideoDeletedEvent").Data;
        Assert.Equal(
            $$$"""
            {"VideoId":{{{id.Value}}},"ProviderVideoId":{"Provider":"YouTube","Value":"BaOAjmj1Sdk","ProviderName":"youtube"},"NoteLocation":{"Value":"Videomatic/Videos/Tides.md"}}
            """,
            deleted);
    }

    [Fact]
    public async Task Each_event_is_saved_once_however_often_its_video_is_saved()
    {
        await using var scope = App.Services.CreateAsyncScope();
        var videos = scope.ServiceProvider.GetRequiredService<IRepository<Video>>();
        var video = Video.Create(ProviderId, _clock);
        await videos.AddAsync(video, Cancellation);
        video.JobClaimed(JobKind.Details, _clock);
        await videos.UpdateAsync(video, Cancellation);
        var details = video.Jobs.Single(job => job.Kind == JobKind.Details).Id;

        video.JobProgressReported(JobKind.Details, new JobProgress(40, "Asking YouTube."));
        await videos.UpdateAsync(video, Cancellation);

        Assert.Equal(
            [
                ("VideoCreatedEvent", $$"""{"VideoId":{{video.Id.Value}}}"""),
                ("JobClaimedEvent", $$"""{"VideoId":{{video.Id.Value}},"JobId":{{details.Value}}}"""),
            ],
            await SavedEventsAsync());
    }

    // Saved outside any command, so nothing but the save itself keeps the two together.
    [Fact]
    public async Task A_video_whose_event_cannot_be_saved_is_not_saved_either()
    {
        await RunSqlAsync(
            """
            CREATE FUNCTION refuse() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE 'refused'; END $$;
            CREATE TRIGGER refuse_events BEFORE INSERT ON "OutboxMessages" EXECUTE FUNCTION refuse();
            """);

        await Assert.ThrowsAsync<DbUpdateException>(() => AddAsync(Video.Create(ProviderId, _clock)));

        await using var scope = App.Services.CreateAsyncScope();
        var videos = scope.ServiceProvider.GetRequiredService<IReadRepository<Video>>();
        Assert.Equal(0, await videos.CountAsync(Cancellation));
    }

    [Fact]
    public async Task A_refused_duplicate_saves_no_event()
    {
        await AddAsync(Video.Create(ProviderId, _clock));

        await Assert.ThrowsAsync<DuplicateException>(() => AddAsync(Video.Create(ProviderId, _clock)));

        Assert.Single(await SavedEventsAsync());
    }

    private async Task ChangeAsync(VideoId id, Action<Video> change)
    {
        await using var scope = App.Services.CreateAsyncScope();
        var videos = scope.ServiceProvider.GetRequiredService<IRepository<Video>>();
        var video = (await videos.GetByIdAsync(id, Cancellation))!;
        change(video);
        await videos.UpdateAsync(video, Cancellation);
    }

    private async Task RunSqlAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync(Cancellation);
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(Cancellation);
    }

    private async Task<VideoId> AddAsync(Video video)
    {
        await using var scope = App.Services.CreateAsyncScope();
        var videos = scope.ServiceProvider.GetRequiredService<IRepository<Video>>();
        await videos.AddAsync(video, Cancellation);
        return video.Id;
    }

    // The table is all there is to look at, as nothing in the app reads it yet.
    private async Task<IReadOnlyList<(string Type, string Data)>> SavedEventsAsync()
    {
        await using var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync(Cancellation);
        await using var command = new NpgsqlCommand(
            """SELECT "Type", "Data" FROM "OutboxMessages" ORDER BY "Id" """, connection);
        await using var rows = await command.ExecuteReaderAsync(Cancellation);
        var events = new List<(string, string)>();
        while (await rows.ReadAsync(Cancellation))
        {
            events.Add((rows.GetString(0), rows.GetString(1)));
        }

        return events;
    }
}
