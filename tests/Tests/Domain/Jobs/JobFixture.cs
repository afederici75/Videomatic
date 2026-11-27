using Videomatic.Domain.Jobs;
using Videomatic.Domain.Jobs.Enumerations;
using Videomatic.Domain.Jobs.Events;
using Videomatic.Domain.Videos.ValueObjects;
using Videomatic.SharedKernel;

namespace Videomatic.Tests.Domain.Jobs;

public sealed class JobFixture
{
    private static readonly DateTime Now = new(2026, 11, 27, 12, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(1);

    private static Job NewJob() => Job.Create(new VideoId(1), "FetchDetailsCommand", "{}", Lane.Details, Now);

    private static Job Claimed(int attempt = 1)
    {
        var job = NewJob();
        var at = Now;
        for (var failed = 1; failed < attempt; failed++)
        {
            job.Claim(at, Lease);
            job.FailAttempt("lost", at);
            at = job.NotBefore;
        }

        job.Claim(at, Lease);
        job.TakeEvents();
        return job;
    }

    [Fact]
    public void A_new_job_waits_with_no_attempt_used()
    {
        var job = NewJob();

        Assert.Equal((JobState.Waiting, 0, Now), (job.State, job.Attempts, job.NotBefore));
    }

    [Theory]
    [InlineData(0, "FetchDetailsCommand", "{}")]
    [InlineData(1, "", "{}")]
    [InlineData(1, "FetchDetailsCommand", " ")]
    public void A_job_needs_a_saved_video_and_its_command(int videoId, string command, string data)
    {
        Assert.Throws<DomainException>(
            () => Job.Create(new VideoId(videoId), command, data, Lane.Details, Now));
    }

    [Fact]
    public void Claiming_uses_an_attempt_and_takes_a_lease()
    {
        var job = NewJob();

        job.Claim(Now, Lease);

        Assert.Equal((JobState.Running, 1, Now + Lease), (job.State, job.Attempts, job.LeaseUntil));
        Assert.NotNull(job.LeaseToken);
    }

    [Fact]
    public void A_job_that_is_not_due_cannot_be_claimed()
    {
        Assert.Throws<DomainException>(() => NewJob().Claim(Now.AddSeconds(-1), Lease));
    }

    [Fact]
    public void A_running_job_is_taken_over_only_once_its_lease_runs_out()
    {
        var job = Claimed();
        var first = job.LeaseToken;

        Assert.Throws<DomainException>(() => job.Claim(Now.AddSeconds(59), Lease));
        job.Claim(Now + Lease, Lease);

        Assert.Equal(2, job.Attempts);
        Assert.NotEqual(first, job.LeaseToken);
    }

    [Fact]
    public void Succeeding_keeps_how_long_it_took_and_clears_the_last_error()
    {
        var job = Claimed(attempt: 2);
        var started = job.StartedOn!.Value;

        job.Succeed(started.AddSeconds(3));

        Assert.Equal(JobState.Succeeded, job.State);
        Assert.Equal(TimeSpan.FromSeconds(3), job.Duration);
        Assert.Null(job.LastError);
        Assert.Null(job.LeaseToken);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 5)]
    public void A_failed_attempt_waits_before_the_next(int attempt, int minutes)
    {
        var job = Claimed(attempt);
        var failed = job.StartedOn!.Value;

        job.FailAttempt("lost", failed);

        Assert.Equal((JobState.Waiting, failed.AddMinutes(minutes), "lost"), (job.State, job.NotBefore, job.LastError));
        Assert.Empty(job.TakeEvents());
    }

    [Fact]
    public void The_third_failed_attempt_gives_the_job_up()
    {
        var job = Claimed(attempt: 3);

        job.FailAttempt("lost", job.StartedOn!.Value);

        Assert.Equal((JobState.Failed, 3, "lost"), (job.State, job.Attempts, job.LastError));
        Assert.IsType<JobGaveUpEvent>(Assert.Single(job.TakeEvents()));
    }

    [Fact]
    public void A_job_can_be_given_up_at_once()
    {
        var job = Claimed();

        job.GiveUp("Private video.", Now);

        Assert.Equal((JobState.Failed, 1), (job.State, job.Attempts));
        Assert.IsType<JobGaveUpEvent>(Assert.Single(job.TakeEvents()));
    }

    [Fact]
    public void A_released_job_gets_its_attempt_back()
    {
        var job = Claimed(attempt: 2);

        job.Release(Now.AddHours(1));

        Assert.Equal((JobState.Waiting, 1, Now.AddHours(1), "lost"), (job.State, job.Attempts, job.NotBefore, job.LastError));
    }

    [Fact]
    public void A_job_whose_last_attempt_never_finished_is_abandoned()
    {
        var job = Claimed(attempt: 3);
        var expired = job.LeaseUntil!.Value;

        Assert.Throws<DomainException>(() => job.Claim(expired, Lease));
        job.Abandon(expired);

        Assert.Equal((JobState.Failed, "The last attempt stopped without finishing."), (job.State, job.LastError));
        Assert.IsType<JobGaveUpEvent>(Assert.Single(job.TakeEvents()));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void A_job_with_a_worker_or_attempts_left_is_not_abandoned(int attempt)
    {
        var job = Claimed(attempt);

        Assert.Throws<DomainException>(
            () => job.Abandon(attempt == 3 ? job.LeaseUntil!.Value.AddSeconds(-1) : job.LeaseUntil!.Value));
    }

    [Fact]
    public void Starting_over_gives_every_attempt_back_and_forgets_the_error()
    {
        var job = Claimed(attempt: 3);
        job.FailAttempt("lost", job.StartedOn!.Value);

        job.Restart(Now);

        Assert.Equal((JobState.Waiting, 0, Now), (job.State, job.Attempts, job.NotBefore));
        Assert.Null(job.LastError);
        Assert.Null(job.Duration);
    }

    [Fact]
    public void A_job_that_has_yet_to_finish_does_not_start_over()
    {
        Assert.Throws<DomainException>(() => NewJob().Restart(Now));
        Assert.Throws<DomainException>(() => Claimed().Restart(Now));
    }

    [Fact]
    public void Only_a_running_job_ends_an_attempt()
    {
        Assert.Throws<DomainException>(() => NewJob().Succeed(Now));
        Assert.Throws<DomainException>(() => NewJob().FailAttempt("lost", Now));
        Assert.Throws<DomainException>(() => NewJob().GiveUp("lost", Now));
        Assert.Throws<DomainException>(() => NewJob().Release(Now));
    }
}
