using System.Diagnostics;

namespace Videomatic.Domain.Videos;

/// <summary>One piece of work on a Video, and how the attempts at it have gone. Only its Video changes it.</summary>
[DebuggerDisplay("{Kind} {State}")]
public sealed class Job : Entity<JobId>, ITraceable
{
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

    /// <summary>How far the latest attempt got, and what the Job is doing or why it waits.</summary>
    public JobProgress Progress { get; private set; } = null!;

    /// <summary>Why the last attempt failed.</summary>
    public string? LastError { get; private set; }

    /// <summary>Whether another attempt may be claimed. The Delete is never given up, so it always has one.</summary>
    public bool HasAttemptsLeft => Kind == JobKind.Delete || Attempts < ImportAttempts;

    /// <summary>The span the Job was added in, which every attempt at it carries on from.</summary>
    public string? TraceParent { get; private set; }

    // Explicit, as only saving it may say.
    void ITraceable.TrackTrace(string? traceParent) => TraceParent = traceParent;

    internal static Job Create(JobKind kind, DateTimeOffset now)
    {
        return new Job
        {
            Kind = kind,
            State = JobState.Waiting,
            EarliestStart = now,
            Progress = new JobProgress(JobProgress.Nothing, WaitingMessage),
        };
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
        Progress = new JobProgress(JobProgress.Nothing, StartingMessage);
    }

    internal void LeaseRenewed(DateTimeOffset now)
    {
        MustBeRunning();
        LeaseUntil = now + LeaseDuration;
    }

    internal void ProgressReported(JobProgress progress)
    {
        if (progress is null)
        {
            throw new DomainException("A progress report requires the Job's progress, and none was given.");
        }

        MustBeRunning();
        Progress = progress;
    }

    internal void Succeeded(DateTimeOffset now)
    {
        ChangeState(JobState.Succeeded);
        EndAttempt(now);
        Progress = new JobProgress(JobProgress.Everything, DoneMessage);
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
        Progress = new JobProgress(JobProgress.Nothing, WaitingMessage);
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
        Progress = new JobProgress(Progress.Percent, GaveUpMessage);
        LastError = error;
    }

    internal void Released(string? message, DateTimeOffset now)
    {
        ChangeState(JobState.Waiting);
        Attempts--;
        EarliestStart = now;
        LeaseUntil = null;
        Progress = new JobProgress(
            JobProgress.Nothing, string.IsNullOrWhiteSpace(message) ? WaitingMessage : message);
    }

    /// <summary>The work is no longer wanted, so an attempt under way is left unfinished.</summary>
    internal void Stopped()
    {
        ChangeState(JobState.Stopped);
        LeaseUntil = null;
        Progress = new JobProgress(Progress.Percent, StoppedMessage);
    }

    // For what leaves the state as it is, which the table cannot check, and for what the Video checks first.
    internal void MustBeRunning()
    {
        if (State != JobState.Running)
        {
            throw new DomainException($"The {Kind} Job given is {State}, not Running.");
        }
    }

    private const int ImportAttempts = 3;

    private const string WaitingMessage = "Waiting";
    private const string StartingMessage = "Starting";
    private const string DoneMessage = "Done";
    private const string GaveUpMessage = "Gave up";
    private const string StoppedMessage = "Stopped";

    // How long a claim holds unless it is renewed.
    private static readonly TimeSpan LeaseDuration = TimeSpan.FromMinutes(1);

    // The wait after the first failed attempt, and after each later one. Picked, not measured.
    private static readonly IReadOnlyList<TimeSpan> RetryDelays =
        [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5)];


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
        LeaseUntil = null;
    }

    // Required by Entity Framework.
    private Job()
    {
    }
}
