using System.Diagnostics;

namespace Videomatic.Domain.Videos;

/// <summary>One piece of work on a Video, and how the attempts at it have gone. Only its Video changes it.</summary>
[DebuggerDisplay("{Kind} {State}")]
public sealed class Job : Entity<JobId>
{
    private const int ImportAttempts = 3;

    // How long a claim holds unless it is renewed.
    private static readonly TimeSpan LeaseDuration = TimeSpan.FromMinutes(1);

    // The wait after the first failed attempt, and after each later one. Picked, not measured.
    private static readonly IReadOnlyList<TimeSpan> RetryDelays =
        [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5)];

    public JobKind Kind { get; private set; }

    public JobState State { get; private set; }

    /// <summary>How many attempts have been used.</summary>
    public int Attempts { get; private set; }

    /// <summary>
    /// The earliest the next attempt may start. A Job's waiting time counts from here, so it moves up when
    /// the Job becomes the next one.
    /// </summary>
    public DateTimeOffset EarliestStart { get; private set; }

    /// <summary>When a Running Job may be claimed again, as its worker is taken to be gone.</summary>
    public DateTimeOffset? LeaseUntil { get; private set; }

    /// <summary>When the latest attempt started.</summary>
    public DateTimeOffset? StartedOn { get; private set; }

    /// <summary>How long the latest finished attempt took.</summary>
    public TimeSpan? Duration { get; private set; }

    /// <summary>How far the attempt under way has got, if it can tell.</summary>
    public JobProgress? Progress { get; private set; }

    /// <summary>What the Job is doing, or why it waits.</summary>
    public string? Message { get; private set; }

    /// <summary>Why the last attempt failed.</summary>
    public string? LastError { get; private set; }

    // The Delete is never given up, so it has no last attempt.
    private bool HasAttemptsLeft => Kind == JobKind.Delete || Attempts < ImportAttempts;

    internal static Job Create(JobKind kind, DateTimeOffset now)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new DomainException("A Job cannot be created without a kind, and the one given is not one.");
        }

        return new Job { Kind = kind, State = JobState.Waiting, EarliestStart = now };
    }

    internal void BecameNext(DateTimeOffset now)
    {
        if (State != JobState.Waiting)
        {
            throw new DomainException($"The {Kind} Job given to become next is {State}, not Waiting.");
        }

        EarliestStart = now;
    }

    internal void Claimed(DateTimeOffset now)
    {
        if (State == JobState.Waiting && now < EarliestStart)
        {
            throw new DomainException($"The {Kind} Job given to claim is not due yet.");
        }

        if (State == JobState.Running && now < LeaseUntil)
        {
            throw new DomainException($"The {Kind} Job given to claim is still held by its lease.");
        }

        if (State == JobState.Running && !HasAttemptsLeft)
        {
            throw new DomainException($"The {Kind} Job given to claim has used its last attempt.");
        }

        ChangeState(JobState.Running);
        Attempts++;
        StartedOn = now;
        LeaseUntil = now + LeaseDuration;
        Duration = null;
        Progress = null;
        Message = null;
    }

    internal void LeaseRenewed(DateTimeOffset now)
    {
        MustBeRunning();
        LeaseUntil = now + LeaseDuration;
    }

    internal void ProgressReported(JobProgress progress, string? message)
    {
        if (progress is null)
        {
            throw new DomainException("A progress report requires how far the Job is, and none was given.");
        }

        MustBeRunning();
        Progress = progress;
        Message = message;
    }

    internal void Succeeded(DateTimeOffset now)
    {
        ChangeState(JobState.Succeeded);
        EndAttempt(now);
        LastError = null;
    }

    /// <summary>The Job waits for its next attempt, or gives up if this was the last.</summary>
    internal void AttemptFailed(string error, DateTimeOffset now)
    {
        RequireError(error);
        if (!HasAttemptsLeft)
        {
            GaveUp(error, now);
            return;
        }

        ChangeState(JobState.Waiting);
        EndAttempt(now);
        EarliestStart = now + RetryDelays[Math.Min(Attempts, RetryDelays.Count) - 1];
        LastError = error;
    }

    internal void GaveUp(string error, DateTimeOffset now)
    {
        RequireError(error);
        if (Kind == JobKind.Delete)
        {
            throw new DomainException("The Job given to give up is the Delete, which is tried until it finishes.");
        }

        ChangeState(JobState.Failed);
        EndAttempt(now);
        LastError = error;
    }

    internal void Released(string? message, DateTimeOffset now)
    {
        ChangeState(JobState.Waiting);
        Attempts--;
        EarliestStart = now;
        DropClaim();
        Message = message;
    }

    /// <summary>The work is no longer wanted, so an attempt under way is left unfinished.</summary>
    internal void Stopped()
    {
        ChangeState(JobState.Stopped);
        DropClaim();
    }

    // For what leaves the state as it is, which the table cannot check, and for what the Video checks first.
    internal void MustBeRunning()
    {
        if (State != JobState.Running)
        {
            throw new DomainException($"The {Kind} Job given is {State}, not Running.");
        }
    }

    // Each state, and the states it can be entered from. Only ChangeState reads it.
    private static readonly IReadOnlyDictionary<JobState, IReadOnlyList<JobState>> AllowedFrom =
        new Dictionary<JobState, IReadOnlyList<JobState>>
        {
            [JobState.Waiting] = [JobState.Running],
            [JobState.Running] = [JobState.Waiting, JobState.Running],
            [JobState.Succeeded] = [JobState.Running],
            [JobState.Failed] = [JobState.Running],
            [JobState.Stopped] = [JobState.Waiting, JobState.Running],
        };

    private void ChangeState(JobState target)
    {
        if (!AllowedFrom[target].Contains(State))
        {
            throw new DomainException($"A Job cannot go from {State} to {target}.");
        }

        State = target;
    }

    private static void RequireError(string error)
    {
        if (string.IsNullOrWhiteSpace(error))
        {
            throw new DomainException("A failed attempt requires an error, and the one given is null or blank.");
        }
    }

    private void EndAttempt(DateTimeOffset now)
    {
        Duration = now - StartedOn;
        DropClaim();
    }

    // What holds only while an attempt is claimed, or says why one waits.
    private void DropClaim()
    {
        LeaseUntil = null;
        Progress = null;
        Message = null;
    }

    // Required by Entity Framework.
    private Job()
    {
    }
}
