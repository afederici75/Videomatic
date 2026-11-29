using Videomatic.Domain.Videos;
using Videomatic.Domain.Videos.Enumerations;
using Videomatic.Domain.Videos.Events;
using Videomatic.Domain.Videos.ValueObjects;
using Videomatic.SharedKernel;
using Videomatic.SharedKernel.Events;

namespace Videomatic.Tests.Domain.Videos;

public sealed class VideoFixture
{
    private const string Reason = "The download was refused.";

    private static readonly ProviderVideoId Id = new(Provider.YouTube, "BaOAjmj1Sdk");
    private static readonly NoteLocation Note = new("Videomatic/Videos/Tides.md");

    [Fact]
    public void A_new_video_is_submitted()
    {
        var video = Video.Create(Id);

        Assert.Equal(VideoState.Submitted, video.State);
        Assert.Equal(Id, video.ProviderVideoId);
        Assert.Null(video.NoteLocation);
        Assert.Null(video.FailureReason);
    }

    [Fact]
    public void A_new_video_files_that_it_was_submitted()
    {
        var video = Video.Create(Id);

        Assert.Equal(new VideoSubmittedEvent(video), Assert.Single(EventsOf(video)));
    }

    [Fact]
    public void A_video_needs_the_providers_id()
    {
        Assert.Throws<DomainException>(() => Video.Create(null!));
    }

    [Fact]
    public void Fetched_details_remember_where_the_note_is()
    {
        var video = AssertAllowed(
            VideoState.Submitted, VideoChange.DetailsFetched, VideoState.DetailsFetched, _ => new VideoDetailsFetchedEvent(default));

        Assert.Equal(Note, video.NoteLocation);
    }

    [Theory]
    [InlineData(VideoState.DetailsFetched)]
    [InlineData(VideoState.AudioDownloaded)]
    [InlineData(VideoState.Ready)]
    [InlineData(VideoState.Failed)]
    [InlineData(VideoState.Deleting)]
    [InlineData(VideoState.Deleted)]
    public void Details_are_fetched_only_for_a_submitted_video(VideoState from) =>
        AssertRefused(from, VideoChange.DetailsFetched);

    [Fact]
    public void Fetched_details_need_the_notes_location() =>
        AssertRejected(video => video.DetailsFetched(null!));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void A_note_location_needs_a_path(string? path)
    {
        Assert.Throws<DomainException>(() => new NoteLocation(path!));
    }

    [Theory]
    [InlineData("/Videomatic/Videos/Tides.md")]
    [InlineData(@"Videomatic\Videos\Tides.md")]
    [InlineData("../Tides.md")]
    [InlineData("Videomatic/../../Tides.md")]
    public void A_note_location_stays_inside_the_vault(string path)
    {
        Assert.Throws<DomainException>(() => new NoteLocation(path));
    }

    [Fact]
    public void A_note_title_may_have_dots_in_it()
    {
        Assert.Equal("Videos/Wait.. what.md", new NoteLocation("Videos/Wait.. what.md").Value);
    }

    [Fact]
    public void Downloaded_audio_keeps_the_note_location()
    {
        var video = AssertAllowed(
            VideoState.DetailsFetched, VideoChange.AudioDownloaded, VideoState.AudioDownloaded, _ => new AudioDownloadedEvent(default));

        Assert.Equal(Note, video.NoteLocation);
    }

    [Theory]
    [InlineData(VideoState.Submitted)]
    [InlineData(VideoState.AudioDownloaded)]
    [InlineData(VideoState.Ready)]
    [InlineData(VideoState.Failed)]
    [InlineData(VideoState.Deleting)]
    [InlineData(VideoState.Deleted)]
    public void Audio_is_downloaded_only_after_the_details(VideoState from) =>
        AssertRefused(from, VideoChange.AudioDownloaded);

    [Fact]
    public void A_transcribed_video_is_ready()
    {
        var video = AssertAllowed(
            VideoState.AudioDownloaded, VideoChange.Transcribed, VideoState.Ready, _ => new VideoTranscribedEvent(default));

        Assert.Equal(Note, video.NoteLocation);
    }

    [Theory]
    [InlineData(VideoState.Submitted)]
    [InlineData(VideoState.DetailsFetched)]
    [InlineData(VideoState.Ready)]
    [InlineData(VideoState.Failed)]
    [InlineData(VideoState.Deleting)]
    [InlineData(VideoState.Deleted)]
    public void A_video_is_transcribed_only_after_its_audio_is_downloaded(VideoState from) =>
        AssertRefused(from, VideoChange.Transcribed);

    [Theory]
    [InlineData(VideoState.Submitted)]
    [InlineData(VideoState.DetailsFetched)]
    [InlineData(VideoState.AudioDownloaded)]
    public void A_failed_video_keeps_the_reason_and_forgets_its_note(VideoState from)
    {
        var video = AssertAllowed(
            from, VideoChange.Failed, VideoState.Failed, _ => new VideoFailedEvent(default));

        Assert.Equal(Reason, video.FailureReason);
        Assert.Null(video.NoteLocation);
    }

    [Theory]
    [InlineData(VideoState.Ready)]
    [InlineData(VideoState.Failed)]
    [InlineData(VideoState.Deleting)]
    [InlineData(VideoState.Deleted)]
    public void A_video_fails_only_while_it_is_imported(VideoState from) =>
        AssertRefused(from, VideoChange.Failed);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void A_failure_needs_a_reason(string? reason) =>
        AssertRejected(video => video.Failed(reason!));

    [Theory]
    [InlineData(VideoState.Submitted)]
    [InlineData(VideoState.DetailsFetched)]
    [InlineData(VideoState.AudioDownloaded)]
    [InlineData(VideoState.Ready)]
    [InlineData(VideoState.Failed)]
    public void Deleting_a_video_clears_why_it_failed_and_keeps_its_note_location(VideoState from)
    {
        var before = In(from).NoteLocation;

        var video = AssertAllowed(
            from, VideoChange.Deleting, VideoState.Deleting, _ => new VideoDeletingEvent(default));

        Assert.Null(video.FailureReason);
        // The Delete still has the note to remove.
        Assert.Equal(before, video.NoteLocation);
    }

    [Theory]
    [InlineData(VideoState.Deleting)]
    [InlineData(VideoState.Deleted)]
    public void A_delete_under_way_or_finished_is_not_started_again(VideoState from) =>
        AssertRefused(from, VideoChange.Deleting);

    [Fact]
    public void A_deleted_video_forgets_its_note()
    {
        var video = AssertAllowed(
            VideoState.Deleting, VideoChange.Deleted, VideoState.Deleted, _ => new VideoDeletedEvent(default));

        Assert.Null(video.NoteLocation);
    }

    [Theory]
    [InlineData(VideoState.Submitted)]
    [InlineData(VideoState.DetailsFetched)]
    [InlineData(VideoState.AudioDownloaded)]
    [InlineData(VideoState.Ready)]
    [InlineData(VideoState.Failed)]
    [InlineData(VideoState.Deleted)]
    public void A_video_is_deleted_only_while_it_is_deleting(VideoState from) =>
        AssertRefused(from, VideoChange.Deleted);

    [Theory]
    [InlineData(VideoState.Submitted)]
    [InlineData(VideoState.DetailsFetched)]
    [InlineData(VideoState.AudioDownloaded)]
    [InlineData(VideoState.Ready)]
    [InlineData(VideoState.Failed)]
    [InlineData(VideoState.Deleted)]
    public void Submitting_a_video_again_starts_it_over(VideoState from)
    {
        var video = AssertAllowed(
            from, VideoChange.Submitted, VideoState.Submitted, video => new VideoSubmittedEvent(video));

        Assert.Null(video.NoteLocation);
        Assert.Null(video.FailureReason);
    }

    [Fact]
    public void A_deleting_video_cannot_be_submitted_again() =>
        AssertRefused(VideoState.Deleting, VideoChange.Submitted);

    private static IReadOnlyList<IDomainEvent> EventsOf(Video video) => ((IHasDomainEvents)video).DomainEvents;

    // A Video brought to the state by the changes that lead there.
    private static Video In(VideoState state) => state switch
    {
        VideoState.Submitted => Video.Create(Id),
        VideoState.DetailsFetched => After(VideoState.Submitted, video => video.DetailsFetched(Note)),
        VideoState.AudioDownloaded => After(VideoState.DetailsFetched, video => video.AudioDownloaded()),
        VideoState.Ready => After(VideoState.AudioDownloaded, video => video.Transcribed()),
        VideoState.Failed => After(VideoState.Submitted, video => video.Failed(Reason)),
        VideoState.Deleting => After(VideoState.Ready, video => video.Deleting()),
        VideoState.Deleted => After(VideoState.Deleting, video => video.Deleted()),
        _ => throw new ArgumentOutOfRangeException(nameof(state)),
    };

    private static Video After(VideoState from, Action<Video> change)
    {
        var video = In(from);
        change(video);
        return video;
    }

    private static void Make(Video video, VideoChange change)
    {
        switch (change)
        {
            case VideoChange.Submitted:
                video.Submitted();
                break;
            case VideoChange.DetailsFetched:
                video.DetailsFetched(Note);
                break;
            case VideoChange.AudioDownloaded:
                video.AudioDownloaded();
                break;
            case VideoChange.Transcribed:
                video.Transcribed();
                break;
            case VideoChange.Failed:
                video.Failed(Reason);
                break;
            case VideoChange.Deleting:
                video.Deleting();
                break;
            case VideoChange.Deleted:
                video.Deleted();
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(change));
        }
    }

    // The change is allowed, moves the Video on and files that one event.
    private static Video AssertAllowed(
        VideoState from, VideoChange change, VideoState to, Func<Video, IDomainEvent> filed)
    {
        var video = In(from);
        var before = EventsOf(video).Count;
        Assert.True(video.Can(change));

        Make(video, change);

        Assert.Equal(to, video.State);
        Assert.Equal(filed(video), Assert.Single(EventsOf(video).Skip(before)));
        return video;
    }

    private static void AssertRefused(VideoState from, VideoChange change)
    {
        var video = In(from);
        Assert.False(video.Can(change));

        AssertUntouched(video, () => Make(video, change));
    }

    // A change that is allowed, asked for with something wrong.
    private static void AssertRejected(Action<Video> change)
    {
        var video = In(VideoState.Submitted);

        AssertUntouched(video, () => change(video));
    }

    private static void AssertUntouched(Video video, Action change)
    {
        var before = (video.State, video.NoteLocation, video.FailureReason, EventsOf(video).Count);

        Assert.Throws<DomainException>(change);

        Assert.Equal(before, (video.State, video.NoteLocation, video.FailureReason, EventsOf(video).Count));
    }
}
