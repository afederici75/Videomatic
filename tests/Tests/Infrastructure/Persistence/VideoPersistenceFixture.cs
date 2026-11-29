using Microsoft.Extensions.DependencyInjection;
using Videomatic.Domain.Videos;
using Videomatic.Domain.Videos.Enumerations;
using Videomatic.Domain.Videos.Events;
using Videomatic.Domain.Videos.ValueObjects;
using Videomatic.SharedKernel.CQRS;
using Videomatic.SharedKernel.Events;

namespace Videomatic.Tests.Infrastructure.Persistence;

/// <summary>What a Video remembers is still there when it is read again.</summary>
public sealed class VideoPersistenceFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    private static readonly ProviderVideoId ProviderId = new(Provider.YouTube, "BaOAjmj1Sdk");
    private static readonly NoteLocation Note = new("Videomatic/Videos/Tides.md");

    [Fact]
    public async Task A_new_video_is_read_back_with_no_note_location()
    {
        var id = await AddAsync(Video.Create(ProviderId));

        var video = await ReadAsync(id);

        Assert.Equal(VideoState.Submitted, video.State);
        Assert.Null(video.NoteLocation);
    }

    [Fact]
    public async Task A_note_location_is_read_back()
    {
        var id = await AddAsync(Video.Create(ProviderId));

        await ChangeAsync(id, video => video.DetailsFetched(Note));

        Assert.Equal(Note, (await ReadAsync(id)).NoteLocation);
    }

    [Fact]
    public async Task A_failure_keeps_the_reason_and_clears_the_note_location()
    {
        var id = await AddAsync(Video.Create(ProviderId));
        await ChangeAsync(id, video => video.DetailsFetched(Note));

        await ChangeAsync(id, video => video.Failed("The download was refused."));

        var video = await ReadAsync(id);
        Assert.Equal((VideoState.Failed, "The download was refused."), (video.State, video.FailureReason));
        Assert.Null(video.NoteLocation);
    }

    [Fact]
    public async Task A_new_videos_event_takes_the_id_the_database_gave()
    {
        var video = Video.Create(ProviderId);
        var id = await AddAsync(video);

        var filed = Assert.IsType<VideoSubmittedEvent>(Assert.Single(((IHasDomainEvents)video).DomainEvents));

        Assert.NotEqual(default, id);
        Assert.Equal(new VideoSubmittedEvent(id), filed.RehydrateFromEntity(video));
    }

    [Fact]
    public async Task A_saved_videos_events_carry_its_id()
    {
        var id = await AddAsync(Video.Create(ProviderId));

        await ChangeAsync(id, video =>
        {
            video.DetailsFetched(Note);
            video.AudioDownloaded();
            video.Transcribed();
            video.Submitted();
            video.Failed("The download was refused.");
            video.Deleting();
            video.Deleted();

            Assert.Equal(
                [
                    new VideoDetailsFetchedEvent(id),
                    new AudioDownloadedEvent(id),
                    new VideoTranscribedEvent(id),
                    new VideoSubmittedEvent(id),
                    new VideoFailedEvent(id),
                    new VideoDeletingEvent(id),
                    new VideoDeletedEvent(id),
                ],
                ((IHasDomainEvents)video).DomainEvents);
        });
    }

    private async Task<VideoId> AddAsync(Video video)
    {
        await using var scope = App.Services.CreateAsyncScope();
        var videos = scope.ServiceProvider.GetRequiredService<IRepository<Video>>();
        await videos.AddAsync(video, Cancellation);
        return video.Id;
    }

    // Each in a scope of its own, so that nothing comes from what an earlier one tracked.
    private async Task ChangeAsync(VideoId id, Action<Video> change)
    {
        await using var scope = App.Services.CreateAsyncScope();
        var videos = scope.ServiceProvider.GetRequiredService<IRepository<Video>>();
        var video = (await videos.GetByIdAsync(id, Cancellation))!;
        change(video);
        await videos.UpdateAsync(video, Cancellation);
    }

    private async Task<Video> ReadAsync(VideoId id)
    {
        await using var scope = App.Services.CreateAsyncScope();
        var videos = scope.ServiceProvider.GetRequiredService<IReadRepository<Video>>();
        return (await videos.GetByIdAsync(id, Cancellation))!;
    }
}
