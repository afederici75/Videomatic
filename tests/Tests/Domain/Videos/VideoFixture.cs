using Videomatic.Domain.Videos;
using Videomatic.Domain.Videos.Enumerations;
using Videomatic.Domain.Videos.Events;
using Videomatic.Domain.Videos.ValueObjects;
using Videomatic.SharedKernel;
using Videomatic.SharedKernel.Events;
using static Videomatic.Tests.Support.VideoAssert;

namespace Videomatic.Tests.Domain.Videos;

public sealed class VideoFixture
{
    private const string Error = "The download was refused.";

    private static readonly ProviderVideoId Id = new(Provider.YouTube, "BaOAjmj1Sdk");
    private static readonly NoteLocation Note = new("Videomatic/Videos/Tides.md");

    private readonly StoppedClock _clock = new();

    [Fact]
    public void A_new_video_is_submitted()
    {
        var video = Video.Create(Id, _clock);

        Assert.Equal(VideoState.Submitted, video.State);
        Assert.Equal(Id, video.ProviderVideoId);
        Assert.Null(video.NoteLocation);
        Assert.Null(video.FailureReason);
    }

    [Fact]
    public void A_new_video_files_that_it_was_created()
    {
        var video = Video.Create(Id, _clock);

        Assert.Equal(new VideoCreatedEvent(video), Assert.Single(EventsOf(video)));
    }

    [Fact]
    public void Every_change_but_progress_and_lease_renewal_raises_the_version()
    {
        var video = Video.Create(Id, _clock);
        Assert.Equal(0, video.Version);

        Raises(() => video.JobClaimed(JobKind.Details, _clock));
        Raises(() => video.JobReleased(JobKind.Details, null, _clock));
        Raises(() => video.JobClaimed(JobKind.Details, _clock));
        Raises(() => video.JobAttemptFailed(JobKind.Details, Error, _clock));
        _clock.Advance(TimeSpan.FromMinutes(1));
        Raises(() => video.JobClaimed(JobKind.Details, _clock));
        Raises(() => video.DetailsFetched(Note, _clock));
        Raises(() => video.JobClaimed(JobKind.Download, _clock));
        Raises(() => video.AudioDownloaded(_clock));
        Raises(() => video.JobClaimed(JobKind.Transcription, _clock));
        Raises(() => video.Transcribed(_clock));
        Raises(() => video.Submitted(_clock));
        // Nothing but its Jobs differs, yet it is a change.
        Raises(() => video.Submitted(_clock));
        Raises(() => video.JobClaimed(JobKind.Details, _clock));
        Raises(() => video.JobGaveUp(JobKind.Details, Error, _clock));
        Raises(video.Failed);
        Raises(() => video.Deleting(_clock));
        Raises(() => video.JobClaimed(JobKind.Delete, _clock));
        Raises(video.Deleted);

        void Raises(Action change)
        {
            var before = video.Version;
            change();
            Assert.Equal(before + 1, video.Version);
        }
    }

    [Fact]
    public void Progress_and_lease_renewal_leave_the_version_as_it_is()
    {
        var video = Video.Create(Id, _clock);
        video.JobClaimed(JobKind.Details, _clock);
        var claimed = video.Version;

        video.JobLeaseRenewed(JobKind.Details, _clock);
        video.JobProgressReported(JobKind.Details, new JobProgress(40, "Asking YouTube."));

        Assert.Equal(claimed, video.Version);
    }

    [Fact]
    public void A_video_needs_the_providers_id()
    {
        Assert.Throws<DomainException>(() => Video.Create(null!, _clock));
    }

    [Fact]
    public void Fetched_details_remember_where_the_note_is()
    {
        var video = AssertAllowed(
            Working(VideoState.Submitted),
            video => video.DetailsFetched(Note, _clock),
            VideoState.DetailsFetched,
            new VideoDetailsFetchedEvent(default));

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
        AssertRefused(In(from), video => video.DetailsFetched(Note, _clock));

    [Fact]
    public void Fetched_details_need_the_notes_location() =>
        AssertRefused(Working(VideoState.Submitted), video => video.DetailsFetched(null!, _clock));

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
            Working(VideoState.DetailsFetched),
            video => video.AudioDownloaded(_clock),
            VideoState.AudioDownloaded,
            new AudioDownloadedEvent(default));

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
        AssertRefused(In(from), video => video.AudioDownloaded(_clock));

    [Fact]
    public void A_transcribed_video_is_ready()
    {
        var video = AssertAllowed(
            Working(VideoState.AudioDownloaded),
            video => video.Transcribed(_clock),
            VideoState.Ready,
            new VideoTranscribedEvent(default));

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
        AssertRefused(In(from), video => video.Transcribed(_clock));

    [Theory]
    [InlineData(VideoState.Submitted)]
    [InlineData(VideoState.DetailsFetched)]
    [InlineData(VideoState.AudioDownloaded)]
    public void A_failed_video_takes_the_jobs_error_as_its_reason_and_forgets_its_note(VideoState from)
    {
        var video = AssertAllowed(
            GivenUp(from), video => video.Failed(), VideoState.Failed, new VideoFailedEvent(default));

        Assert.Equal(Error, video.FailureReason);
        Assert.Null(video.NoteLocation);
    }

    [Fact]
    public void A_failed_video_stops_the_jobs_still_waiting()
    {
        var video = GivenUp(VideoState.DetailsFetched);

        video.Failed();

        Assert.Equal(
            [
                (JobKind.Details, JobState.Succeeded),
                (JobKind.Download, JobState.Failed),
                (JobKind.Transcription, JobState.Stopped),
            ],
            JobsOf(video));
    }

    [Theory]
    [InlineData(VideoState.Submitted)]
    [InlineData(VideoState.DetailsFetched)]
    [InlineData(VideoState.AudioDownloaded)]
    [InlineData(VideoState.Ready)]
    [InlineData(VideoState.Failed)]
    [InlineData(VideoState.Deleting)]
    [InlineData(VideoState.Deleted)]
    public void A_video_is_not_failed_unless_a_job_has_just_given_up(VideoState from) =>
        AssertRefused(In(from), video => video.Failed());

    [Fact]
    public void A_video_is_not_failed_while_its_job_has_attempts_left()
    {
        var video = Working(VideoState.Submitted);
        video.JobAttemptFailed(JobKind.Details, Error, _clock);

        AssertRefused(video, video => video.Failed());
    }

    [Fact]
    public void A_video_being_deleted_is_not_failed_though_a_job_gave_up()
    {
        var video = GivenUp(VideoState.Submitted);
        video.Deleting(_clock);

        AssertRefused(video, video => video.Failed());
    }

    [Theory]
    [InlineData(VideoState.Submitted)]
    [InlineData(VideoState.DetailsFetched)]
    [InlineData(VideoState.AudioDownloaded)]
    [InlineData(VideoState.Ready)]
    [InlineData(VideoState.Failed)]
    public void Deleting_a_video_clears_why_it_failed_and_keeps_its_note_location(VideoState from)
    {
        var subject = In(from);
        var before = subject.NoteLocation;

        var video = AssertAllowed(
            subject, video => video.Deleting(_clock), VideoState.Deleting, new VideoDeletingEvent(default));

        Assert.Null(video.FailureReason);
        // The Delete still has the note to remove.
        Assert.Equal(before, video.NoteLocation);
    }

    [Theory]
    [InlineData(VideoState.Deleting)]
    [InlineData(VideoState.Deleted)]
    public void A_delete_under_way_or_finished_is_not_started_again(VideoState from) =>
        AssertRefused(In(from), video => video.Deleting(_clock));

    [Fact]
    public void A_deleted_video_keeps_where_its_note_was_and_files_itself_as_deleted()
    {
        var video = Working(VideoState.Deleting);
        var before = EventsOf(video).Count;

        video.Deleted();

        Assert.Equal(VideoState.Deleted, video.State);
        Assert.Equal(Note, video.NoteLocation);
        Assert.Equal(new VideoDeletedEvent(video), Assert.Single(EventsOf(video).Skip(before)));
    }

    [Theory]
    [InlineData(VideoState.Submitted)]
    [InlineData(VideoState.DetailsFetched)]
    [InlineData(VideoState.AudioDownloaded)]
    [InlineData(VideoState.Ready)]
    [InlineData(VideoState.Failed)]
    [InlineData(VideoState.Deleted)]
    public void A_video_is_deleted_only_while_it_is_deleting(VideoState from) =>
        AssertRefused(In(from), video => video.Deleted());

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
            In(from), video => video.Submitted(_clock), VideoState.Submitted, new VideoSubmittedEvent(default));

        Assert.Null(video.NoteLocation);
        Assert.Null(video.FailureReason);
    }

    [Fact]
    public void A_deleting_video_cannot_be_submitted_again() =>
        AssertRefused(In(VideoState.Deleting), video => video.Submitted(_clock));

    [Theory]
    [InlineData(VideoState.Submitted, JobKind.Details)]
    [InlineData(VideoState.DetailsFetched, JobKind.Download)]
    [InlineData(VideoState.AudioDownloaded, JobKind.Transcription)]
    public void A_video_does_not_move_on_until_its_job_is_running(VideoState from, JobKind kind)
    {
        var video = In(from);

        AssertRefused(video, video => MoveOn(video));

        video.JobClaimed(kind, _clock);
        MoveOn(video);
        Assert.Equal(JobState.Succeeded, JobOf(video, kind).State);
    }

    [Theory]
    [InlineData(VideoState.Submitted, JobKind.Details)]
    [InlineData(VideoState.DetailsFetched, JobKind.Download)]
    [InlineData(VideoState.AudioDownloaded, JobKind.Transcription)]
    public void Moving_on_keeps_how_long_the_job_took_and_clears_its_last_error(VideoState from, JobKind kind)
    {
        var video = Working(from);
        video.JobAttemptFailed(kind, Error, _clock);
        _clock.Advance(TimeSpan.FromMinutes(1));
        video.JobClaimed(kind, _clock);
        video.JobProgressReported(kind, new JobProgress(90, "Nearly there."));
        _clock.Advance(TimeSpan.FromSeconds(3));

        MoveOn(video);

        var job = JobOf(video, kind);
        Assert.Equal((JobState.Succeeded, TimeSpan.FromSeconds(3)), (job.State, job.Duration));
        Assert.Null(job.LastError);
        Assert.Null(job.LeaseUntil);
        Assert.Equal(new JobProgress(100, "Done"), job.Progress);
    }

    [Theory]
    [InlineData(VideoState.Submitted, JobKind.Download)]
    [InlineData(VideoState.DetailsFetched, JobKind.Transcription)]
    public void The_next_jobs_waiting_time_counts_from_when_it_becomes_next(VideoState from, JobKind next)
    {
        var video = Working(from);
        _clock.Advance(TimeSpan.FromMinutes(10));

        MoveOn(video);

        Assert.Equal(_clock.Now, JobOf(video, next).EarliestStart);
    }

    [Theory]
    [InlineData(
        VideoState.Submitted, JobState.Stopped, JobState.Stopped, JobState.Stopped)]
    [InlineData(
        VideoState.DetailsFetched, JobState.Succeeded, JobState.Stopped, JobState.Stopped)]
    [InlineData(
        VideoState.Ready, JobState.Succeeded, JobState.Succeeded, JobState.Succeeded)]
    [InlineData(
        VideoState.Failed, JobState.Failed, JobState.Stopped, JobState.Stopped)]
    public void Deleting_stops_the_import_jobs_still_to_finish_and_adds_the_delete_job(
        VideoState from, JobState details, JobState download, JobState transcription)
    {
        var video = In(from);
        _clock.Advance(TimeSpan.FromMinutes(10));

        video.Deleting(_clock);

        Assert.Equal(
            [
                (JobKind.Details, details),
                (JobKind.Download, download),
                (JobKind.Transcription, transcription),
                (JobKind.Delete, JobState.Waiting),
            ],
            JobsOf(video));
        Assert.Equal(_clock.Now, JobOf(video, JobKind.Delete).EarliestStart);
    }

    [Fact]
    public void Deleting_stops_a_running_job_which_can_then_save_nothing()
    {
        var video = Working(VideoState.DetailsFetched);
        video.JobProgressReported(JobKind.Download, new JobProgress(40, "Downloading."));

        video.Deleting(_clock);

        var job = JobOf(video, JobKind.Download);
        Assert.Equal(JobState.Stopped, job.State);
        Assert.Null(job.LeaseUntil);
        Assert.Equal(new JobProgress(40, "Stopped"), job.Progress);
        AssertRefused(video, video => video.AudioDownloaded(_clock));
        AssertRefused(video, video => video.JobLeaseRenewed(JobKind.Download, _clock));
        AssertRefused(video, video => video.JobProgressReported(JobKind.Download, new JobProgress(50, "Downloading.")));
        AssertRefused(video, video => video.JobAttemptFailed(JobKind.Download, Error, _clock));
    }

    [Fact]
    public void A_video_is_not_deleted_until_its_delete_job_is_running() =>
        AssertRefused(In(VideoState.Deleting), video => video.Deleted());

    [Fact]
    public void A_deleted_video_has_no_jobs()
    {
        Assert.Empty(In(VideoState.Deleted).Jobs);
    }

    [Theory]
    [InlineData(VideoState.Submitted)]
    [InlineData(VideoState.Ready)]
    [InlineData(VideoState.Failed)]
    [InlineData(VideoState.Deleted)]
    public void Submitting_again_replaces_the_jobs_with_three_fresh_ones(VideoState from)
    {
        var video = In(from);
        var old = video.Jobs.ToList();
        _clock.Advance(TimeSpan.FromMinutes(10));

        video.Submitted(_clock);

        Assert.Equal(
            [
                (JobKind.Details, JobState.Waiting, 0, _clock.Now),
                (JobKind.Download, JobState.Waiting, 0, _clock.Now),
                (JobKind.Transcription, JobState.Waiting, 0, _clock.Now),
            ],
            video.Jobs.Select(job => (job.Kind, job.State, job.Attempts, job.EarliestStart)));
        Assert.Empty(video.Jobs.Intersect(old));
    }

    [Fact]
    public void A_run_from_before_a_new_submission_can_save_nothing()
    {
        var video = Working(VideoState.Submitted);

        video.Submitted(_clock);

        AssertRefused(video, video => video.DetailsFetched(Note, _clock));
    }

    [Fact]
    public void The_delete_job_has_no_last_attempt()
    {
        var video = In(VideoState.Deleting);
        var waits = new List<TimeSpan>();
        for (var attempt = 1; attempt <= 5; attempt++)
        {
            video.JobClaimed(JobKind.Delete, _clock);
            video.JobAttemptFailed(JobKind.Delete, Error, _clock);
            var wait = JobOf(video, JobKind.Delete).EarliestStart - _clock.Now;
            waits.Add(wait);
            _clock.Advance(wait);
        }

        Assert.Equal([.. new[] { 1, 5, 5, 5, 5 }.Select(minutes => TimeSpan.FromMinutes(minutes))], waits);
        Assert.Equal((JobState.Waiting, 5), (JobOf(video, JobKind.Delete).State, JobOf(video, JobKind.Delete).Attempts));
    }

    [Fact]
    public void A_delete_job_that_never_finished_is_always_claimed_again()
    {
        var video = In(VideoState.Deleting);
        for (var attempt = 1; attempt <= 5; attempt++)
        {
            video.JobClaimed(JobKind.Delete, _clock);
            _clock.Advance(TimeSpan.FromMinutes(1));
        }

        Assert.Equal(5, JobOf(video, JobKind.Delete).Attempts);
    }

    [Fact]
    public void The_delete_job_is_never_given_up() =>
        AssertRefused(Working(VideoState.Deleting), video => video.JobGaveUp(JobKind.Delete, Error, _clock));

    private static IEnumerable<(JobKind, JobState)> JobsOf(Video video) =>
        video.Jobs.Select(job => (job.Kind, job.State));

    // A Video brought to the state by the changes that lead there.
    private Video In(VideoState state) => state switch
    {
        VideoState.Submitted => Video.Create(Id, _clock),
        VideoState.DetailsFetched => MoveOn(Working(VideoState.Submitted)),
        VideoState.AudioDownloaded => MoveOn(Working(VideoState.DetailsFetched)),
        VideoState.Ready => MoveOn(Working(VideoState.AudioDownloaded)),
        VideoState.Failed => After(GivenUp(VideoState.Submitted), video => video.Failed()),
        VideoState.Deleting => After(In(VideoState.Ready), video => video.Deleting(_clock)),
        VideoState.Deleted => After(Working(VideoState.Deleting), video => video.Deleted()),
        _ => throw new ArgumentOutOfRangeException(nameof(state)),
    };

    // The same, with the Job that state calls for under way.
    private Video Working(VideoState state) => After(In(state), video => video.JobClaimed(KindFor(state), _clock));

    // The same again, that Job having then given up.
    private Video GivenUp(VideoState state) =>
        After(Working(state), video => video.JobGaveUp(KindFor(state), Error, _clock));

    // The change a successful import Job brings.
    private Video MoveOn(Video video)
    {
        Action<Video> change = video.State switch
        {
            VideoState.Submitted => video => video.DetailsFetched(Note, _clock),
            VideoState.DetailsFetched => video => video.AudioDownloaded(_clock),
            VideoState.AudioDownloaded => video => video.Transcribed(_clock),
            _ => throw new ArgumentOutOfRangeException(nameof(video)),
        };
        return After(video, change);
    }

    private static JobKind KindFor(VideoState state) => state switch
    {
        VideoState.Submitted => JobKind.Details,
        VideoState.DetailsFetched => JobKind.Download,
        VideoState.AudioDownloaded => JobKind.Transcription,
        VideoState.Deleting => JobKind.Delete,
        _ => throw new ArgumentOutOfRangeException(nameof(state)),
    };

    private static Video After(Video video, Action<Video> change)
    {
        change(video);
        return video;
    }

    // The change moves the Video on and files that one event.
    private static Video AssertAllowed(Video video, Action<Video> change, VideoState to, IDomainEvent filed)
    {
        var before = EventsOf(video).Count;

        change(video);

        Assert.Equal(to, video.State);
        Assert.Equal(filed, Assert.Single(EventsOf(video).Skip(before)));
        return video;
    }
}
