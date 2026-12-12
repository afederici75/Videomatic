using Videomatic.Domain.Videos;
using Videomatic.Domain.Videos.Enumerations;
using Videomatic.Domain.Videos.Events;
using Videomatic.Domain.Videos.ValueObjects;
using Videomatic.SharedKernel;
using Videomatic.SharedKernel.Events;
using static Videomatic.Tests.Support.VideoAssert;

namespace Videomatic.Tests.Domain.Videos;

/// <summary>A Job is reached only through its Video, so it is tested there.</summary>
public sealed class JobFixture
{
    private const string Error = "The connection was lost.";

    private static readonly ProviderVideoId Id = new(Provider.YouTube, "BaOAjmj1Sdk");

    private static readonly JobProgress Asking = new(40, "Asking YouTube.");

    private readonly StoppedClock _clock = new();

    [Fact]
    public void A_new_video_has_its_three_import_jobs_waiting_with_no_attempt_used()
    {
        var video = Video.Create(Id, _clock);

        Assert.Equal(
            [
                (JobKind.Details, JobState.Waiting, 0, _clock.Now),
                (JobKind.Download, JobState.Waiting, 0, _clock.Now),
                (JobKind.Transcription, JobState.Waiting, 0, _clock.Now),
            ],
            video.Jobs.Select(job => (job.Kind, job.State, job.Attempts, job.EarliestStart)));
        Assert.All(video.Jobs, job => Assert.Equal(new JobProgress(0, "Waiting"), job.Progress));
    }

    [Fact]
    public void Claiming_a_job_uses_an_attempt_takes_a_lease_and_files_it()
    {
        var video = Submitted();

        var filed = FiledBy(video, video => video.JobClaimed(JobKind.Details, _clock));

        var job = JobOf(video, JobKind.Details);
        Assert.Equal(
            (JobState.Running, 1, _clock.Now, _clock.Now.AddMinutes(1)),
            (job.State, job.Attempts, job.StartedOn, job.LeaseUntil));
        Assert.Equal(new JobProgress(0, "Starting"), job.Progress);
        Assert.Equal(new JobClaimedEvent(video.Id, video.ProviderVideoId, job.Id), Assert.Single(filed));
    }

    [Theory]
    [InlineData(JobKind.Download)]
    [InlineData(JobKind.Transcription)]
    [InlineData(JobKind.Delete)]
    public void Only_the_job_the_videos_state_calls_for_is_claimed(JobKind kind) =>
        AssertRefused(Submitted(), video => video.JobClaimed(kind, _clock));

    [Fact]
    public void A_running_job_is_held_until_its_lease_runs_out()
    {
        var video = Submitted();
        video.JobClaimed(JobKind.Details, _clock);
        var job = JobOf(video, JobKind.Details);

        Assert.True(job.IsHeld(_clock.Now.AddSeconds(59)));
        Assert.False(job.IsHeld(_clock.Now.AddMinutes(1)));
        Assert.False(JobOf(video, JobKind.Download).IsHeld(_clock.Now));
    }

    [Fact]
    public void A_job_that_waits_for_its_next_attempt_is_not_due_until_its_earliest_start()
    {
        var video = Submitted();
        video.JobClaimed(JobKind.Details, _clock);
        video.JobAttemptFailed(JobKind.Details, Error, _clock);
        var job = JobOf(video, JobKind.Details);

        Assert.True(job.IsNotDue(_clock.Now.AddSeconds(59)));
        Assert.False(job.IsNotDue(job.EarliestStart));
    }

    [Fact]
    public void A_running_job_whose_lease_ran_out_on_its_last_attempt_has_lost_it()
    {
        var video = Submitted();
        for (var attempt = 0; attempt < 3; attempt++)
        {
            video.JobClaimed(JobKind.Details, _clock);
            Assert.False(JobOf(video, JobKind.Details).LostItsLastAttempt(_clock.Now));
            _clock.Advance(TimeSpan.FromMinutes(2));
        }

        var job = JobOf(video, JobKind.Details);
        Assert.True(job.LostItsLastAttempt(_clock.Now));
        Assert.False(job.LostItsLastAttempt(job.StartedOn!.Value.AddSeconds(30)));
    }

    [Fact]
    public void The_next_start_is_the_end_of_the_lease_of_a_running_job_or_the_earliest_start_after_a_failed_attempt()
    {
        var video = Submitted();
        var job = JobOf(video, JobKind.Details);
        Assert.Null(job.NextStart());

        video.JobClaimed(JobKind.Details, _clock);
        Assert.Equal(_clock.Now.AddMinutes(1), job.NextStart());

        video.JobAttemptFailed(JobKind.Details, Error, _clock);
        Assert.Equal(job.EarliestStart, job.NextStart());
    }

    [Fact]
    public void A_running_job_is_claimed_again_only_once_its_lease_runs_out()
    {
        var video = Claimed();

        _clock.Advance(TimeSpan.FromSeconds(59));
        AssertRefused(video, video => video.JobClaimed(JobKind.Details, _clock));

        _clock.Advance(TimeSpan.FromSeconds(1));
        video.JobClaimed(JobKind.Details, _clock);

        var job = JobOf(video, JobKind.Details);
        Assert.Equal((JobState.Running, 2, _clock.Now), (job.State, job.Attempts, job.StartedOn));
    }

    [Fact]
    public void A_job_whose_last_attempt_never_finished_is_not_claimed_again()
    {
        var video = Claimed(attempt: 3);

        _clock.Advance(TimeSpan.FromMinutes(1));

        AssertRefused(video, video => video.JobClaimed(JobKind.Details, _clock));
    }

    [Fact]
    public void Renewing_the_lease_moves_it_on_and_files_nothing()
    {
        var video = Claimed();
        _clock.Advance(TimeSpan.FromSeconds(40));

        var filed = FiledBy(video, video => video.JobLeaseRenewed(JobKind.Details, _clock));

        var job = JobOf(video, JobKind.Details);
        Assert.Equal((JobState.Running, 1, _clock.Now.AddMinutes(1)), (job.State, job.Attempts, job.LeaseUntil));
        Assert.Empty(filed);
    }

    [Fact]
    public void Progress_is_kept_on_the_job_and_files_nothing()
    {
        var video = Claimed();

        var filed = FiledBy(video, video => video.JobProgressReported(JobKind.Details, Asking));

        Assert.Equal(Asking, JobOf(video, JobKind.Details).Progress);
        Assert.Empty(filed);
    }

    [Fact]
    public void A_progress_report_needs_a_progress() =>
        AssertRefused(Claimed(), video => video.JobProgressReported(JobKind.Details, null!));

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void Progress_is_a_percentage(int percent)
    {
        Assert.Throws<DomainException>(() => new JobProgress(percent, "Asking YouTube."));
    }

    [Fact]
    public void A_progress_needs_a_message_which_may_be_empty()
    {
        Assert.Throws<DomainException>(() => new JobProgress(40, null!));
        Assert.Empty(new JobProgress(40, "  ").Message);
    }

    [Fact]
    public void Only_a_running_job_renews_its_lease_or_reports_progress()
    {
        var video = Submitted();

        AssertRefused(video, video => video.JobLeaseRenewed(JobKind.Details, _clock));
        AssertRefused(video, video => video.JobProgressReported(JobKind.Details, Asking));
    }

    [Fact]
    public void A_released_job_waits_says_why_and_gets_its_attempt_back()
    {
        var video = Claimed(attempt: 2);
        video.JobProgressReported(JobKind.Details, Asking);
        _clock.Advance(TimeSpan.FromSeconds(5));

        var filed = FiledBy(
            video, video => video.JobReleased(JobKind.Details, "The Vault is out of reach.", _clock));

        var job = JobOf(video, JobKind.Details);
        Assert.Equal((JobState.Waiting, 1, _clock.Now), (job.State, job.Attempts, job.EarliestStart));
        Assert.Equal(new JobProgress(0, "The Vault is out of reach."), job.Progress);
        Assert.Null(job.LeaseUntil);
        Assert.Equal(new JobReleasedEvent(video.Id, video.ProviderVideoId, job.Id), Assert.Single(filed));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void A_job_released_without_a_reason_just_waits(string? message)
    {
        var video = Claimed();

        video.JobReleased(JobKind.Details, message, _clock);

        Assert.Equal(new JobProgress(0, "Waiting"), JobOf(video, JobKind.Details).Progress);
    }

    [Fact]
    public void A_new_attempt_starts_over()
    {
        var video = Claimed();
        video.JobReleased(JobKind.Details, "The Vault is out of reach.", _clock);

        video.JobClaimed(JobKind.Details, _clock);

        Assert.Equal(new JobProgress(0, "Starting"), JobOf(video, JobKind.Details).Progress);
    }

    [Fact]
    public void Only_a_running_job_is_released() =>
        AssertRefused(Submitted(), video => video.JobReleased(JobKind.Details, null, _clock));

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 5)]
    public void A_failed_attempt_keeps_the_error_and_waits_before_the_next(int attempt, int minutes)
    {
        var video = Claimed(attempt);
        _clock.Advance(TimeSpan.FromSeconds(3));
        var failed = _clock.Now;

        var filed = FiledBy(video, video => video.JobAttemptFailed(JobKind.Details, Error, _clock));

        var job = JobOf(video, JobKind.Details);
        Assert.Equal(
            (JobState.Waiting, attempt, failed.AddMinutes(minutes), TimeSpan.FromSeconds(3), Error),
            (job.State, job.Attempts, job.EarliestStart, job.Duration, job.LastError));
        Assert.Null(job.LeaseUntil);
        Assert.Equal(new JobProgress(0, "Waiting"), job.Progress);
        Assert.Equal(new JobAttemptFailedEvent(video.Id, video.ProviderVideoId, job.Id), Assert.Single(filed));

        _clock.Advance(TimeSpan.FromMinutes(minutes) - TimeSpan.FromSeconds(1));
        AssertRefused(video, video => video.JobClaimed(JobKind.Details, _clock));
        _clock.Advance(TimeSpan.FromSeconds(1));
        video.JobClaimed(JobKind.Details, _clock);
        Assert.Equal(Error, JobOf(video, JobKind.Details).LastError);
    }

    [Fact]
    public void The_third_failed_attempt_gives_the_job_up_and_files_only_that()
    {
        var video = Claimed(attempt: 3);

        var filed = FiledBy(video, video => video.JobAttemptFailed(JobKind.Details, Error, _clock));

        var job = JobOf(video, JobKind.Details);
        Assert.Equal((JobState.Failed, 3, Error), (job.State, job.Attempts, job.LastError));
        Assert.Equal(new JobGaveUpEvent(video.Id, video.ProviderVideoId, job.Id), Assert.Single(filed));
    }

    [Fact]
    public void A_job_can_be_given_up_at_once()
    {
        var video = Claimed();
        video.JobProgressReported(JobKind.Details, Asking);
        _clock.Advance(TimeSpan.FromSeconds(2));

        var filed = FiledBy(video, video => video.JobGaveUp(JobKind.Details, Error, _clock));

        var job = JobOf(video, JobKind.Details);
        Assert.Equal(
            (JobState.Failed, 1, TimeSpan.FromSeconds(2), Error),
            (job.State, job.Attempts, job.Duration, job.LastError));
        Assert.Null(job.LeaseUntil);
        Assert.Equal(new JobProgress(40, "Gave up"), job.Progress);
        Assert.Equal(new JobGaveUpEvent(video.Id, video.ProviderVideoId, job.Id), Assert.Single(filed));
    }

    [Fact]
    public void A_job_whose_last_attempt_never_finished_can_be_given_up()
    {
        var video = Claimed(attempt: 3);
        _clock.Advance(TimeSpan.FromMinutes(1));

        video.JobGaveUp(JobKind.Details, Error, _clock);

        Assert.Equal(JobState.Failed, JobOf(video, JobKind.Details).State);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void A_failure_needs_an_error(string? error)
    {
        var video = Claimed();

        AssertRefused(video, video => video.JobAttemptFailed(JobKind.Details, error!, _clock));
        AssertRefused(video, video => video.JobGaveUp(JobKind.Details, error!, _clock));
    }

    [Fact]
    public void Only_a_running_job_fails_an_attempt_or_gives_up()
    {
        var video = Submitted();

        AssertRefused(video, video => video.JobAttemptFailed(JobKind.Details, Error, _clock));
        AssertRefused(video, video => video.JobGaveUp(JobKind.Details, Error, _clock));
    }

    [Fact]
    public void A_job_that_gave_up_is_not_claimed()
    {
        var video = Claimed();
        video.JobGaveUp(JobKind.Details, Error, _clock);

        AssertRefused(video, video => video.JobClaimed(JobKind.Details, _clock));
    }

    private static IReadOnlyList<IDomainEvent> FiledBy(Video video, Action<Video> change)
    {
        var before = EventsOf(video).Count;
        change(video);
        return [.. EventsOf(video).Skip(before)];
    }

    private Video Submitted() => Video.Create(Id, _clock);

    // A new Video whose details Job is on that attempt, each earlier one having failed to finish.
    private Video Claimed(int attempt = 1)
    {
        var video = Submitted();
        video.JobClaimed(JobKind.Details, _clock);
        for (var unfinished = 1; unfinished < attempt; unfinished++)
        {
            _clock.Advance(TimeSpan.FromMinutes(1));
            video.JobClaimed(JobKind.Details, _clock);
        }

        return video;
    }
}
