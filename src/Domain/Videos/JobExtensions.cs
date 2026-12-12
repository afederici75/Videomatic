namespace Videomatic.Domain.Videos;

/// <summary>Questions about a Job's state at a time, which a worker asks before it starts or after it has handled one.</summary>
public static class JobExtensions
{
    /// <summary>A worker's attempt may still be at work: the Job is Running and its lease has not run out.</summary>
    public static bool IsHeld(this Job job, DateTimeOffset now) =>
        job.State == JobState.Running && now < job.LeaseUntil;

    /// <summary>The Job waits for its next attempt, which may not start yet.</summary>
    public static bool IsNotDue(this Job job, DateTimeOffset now) =>
        job.State == JobState.Waiting && now < job.EarliestStart;

    /// <summary>An attempt began, its worker is gone, and no attempt is left to use.</summary>
    public static bool LostItsLastAttempt(this Job job, DateTimeOffset now) =>
        job.State == JobState.Running && !job.IsHeld(now) && !job.HasAttemptsLeft;

    /// <summary>
    /// When a worker that has handled the Job's event is to try it again: after the lease of a Running Job, or at
    /// the earliest start of one whose attempt failed. Null if none is awaited, as for a Job not yet claimed.
    /// </summary>
    public static DateTimeOffset? NextStart(this Job job) => job.State switch
    {
        JobState.Waiting when job.Attempts > 0 => job.EarliestStart,
        JobState.Running => job.LeaseUntil,
        _ => null,
    };
}
