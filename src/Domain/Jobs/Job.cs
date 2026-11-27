namespace Videomatic.Domain.Jobs;

/// <summary>
/// One piece of work on a Video: the command that does it, and how the attempts at it have gone. A
/// worker holds a Running Job by a lease, which it renews for as long as the work takes.
/// </summary>
public sealed class Job : Entity<JobId>, IAggregateRoot
{
    public const int MaxAttempts = 3;

    private const string UnfinishedLastAttempt = "The last attempt stopped without finishing.";

    // The wait after the first failed attempt and after the second. Chosen, not measured.
    private static readonly TimeSpan[] RetryDelays = [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5)];

    private Job()
    {
    }

    public VideoId VideoId { get; private set; }

    /// <summary>The class name of the command that does the work.</summary>
    public string Command { get; private set; } = null!;

    /// <summary>The command's contents, from which it is rebuilt.</summary>
    public string Data { get; private set; } = null!;

    public Lane Lane { get; private set; }

    public JobState State { get; private set; }

    /// <summary>How many attempts have been used.</summary>
    public int Attempts { get; private set; }

    /// <summary>The earliest a Waiting Job may be claimed.</summary>
    public DateTime NotBefore { get; private set; }

    /// <summary>Tells this claim from any other, so that a worker that lost it cannot save.</summary>
    public Guid? LeaseToken { get; private set; }

    public DateTime? LeaseUntil { get; private set; }

    /// <summary>When the latest attempt started.</summary>
    public DateTime? StartedOn { get; private set; }

    /// <summary>How long the attempt that ended the Job took.</summary>
    public TimeSpan? Duration { get; private set; }

    /// <summary>Why the Job last stopped short of succeeding.</summary>
    public string? LastError { get; private set; }

    /// <exception cref="DomainException">Something the Job needs is missing.</exception>
    public static Job Create(VideoId videoId, string command, string data, Lane lane, DateTime now)
    {
        if (videoId.Value <= 0)
        {
            throw new DomainException("A Job works on a saved Video.");
        }

        if (string.IsNullOrWhiteSpace(command) || string.IsNullOrWhiteSpace(data))
        {
            throw new DomainException("A Job needs its command.");
        }

        return new Job
        {
            VideoId = videoId,
            Command = command,
            Data = data,
            Lane = lane,
            State = JobState.Waiting,
            NotBefore = now,
        };
    }

    /// <summary>Whether the Job is Running and nobody has renewed its lease in time.</summary>
    public bool HasExpiredLease(DateTime now) => State == JobState.Running && LeaseUntil <= now;

    /// <summary>
    /// Takes the Job for one attempt: one that is Waiting and due, or one whose worker stopped renewing
    /// the lease.
    /// </summary>
    /// <exception cref="DomainException">The Job cannot be claimed.</exception>
    public void Claim(DateTime now, TimeSpan lease)
    {
        var due = State == JobState.Waiting && NotBefore <= now;
        if (!due && !(HasExpiredLease(now) && Attempts < MaxAttempts))
        {
            throw new DomainException("The Job cannot be claimed.");
        }

        State = JobState.Running;
        Attempts++;
        LeaseToken = Guid.NewGuid();
        LeaseUntil = now + lease;
        StartedOn = now;
    }

    public void Succeed(DateTime now)
    {
        MustBeRunning();
        Finish(now);
        State = JobState.Succeeded;
        LastError = null;
    }

    /// <summary>The attempt failed. The Job waits for the next one, or gives up after the last.</summary>
    public void FailAttempt(string error, DateTime now)
    {
        MustBeRunning();
        if (Attempts >= MaxAttempts)
        {
            GiveUp(error, now);
            return;
        }

        Finish(now);
        State = JobState.Waiting;
        NotBefore = now + RetryDelays[Attempts - 1];
        LastError = error;
    }

    /// <summary>The Job will not be tried again.</summary>
    public void GiveUp(string error, DateTime now)
    {
        MustBeRunning();
        Finish(now);
        State = JobState.Failed;
        LastError = error;
        Raise(new JobGaveUpEvent(Id, VideoId));
    }

    /// <summary>Gives up a Job whose last attempt crashed, which nothing else would ever end.</summary>
    /// <exception cref="DomainException">The Job still has a worker, or attempts left.</exception>
    public void Abandon(DateTime now)
    {
        if (!HasExpiredLease(now) || Attempts < MaxAttempts)
        {
            throw new DomainException("The Job is not abandoned.");
        }

        GiveUp(UnfinishedLastAttempt, now);
    }

    /// <summary>Hands the Job back without using the attempt, as on shutdown.</summary>
    /// <param name="notBefore">The earliest it may be claimed again.</param>
    /// <param name="reason">Why it waits, if the person should be told.</param>
    public void Release(DateTime notBefore, string? reason = null)
    {
        MustBeRunning();
        State = JobState.Waiting;
        Attempts--;
        NotBefore = notBefore;
        LastError = reason ?? LastError;
        DropLease();
    }

    /// <summary>Starts the work over, with every attempt available again.</summary>
    /// <exception cref="DomainException">The Job has yet to finish.</exception>
    public void Restart(DateTime now)
    {
        if (State is not (JobState.Succeeded or JobState.Failed))
        {
            throw new DomainException("Only a finished Job starts over.");
        }

        State = JobState.Waiting;
        Attempts = 0;
        NotBefore = now;
        StartedOn = null;
        Duration = null;
        LastError = null;
        DropLease();
    }

    private void Finish(DateTime now)
    {
        Duration = now - StartedOn;
        DropLease();
    }

    private void DropLease()
    {
        LeaseToken = null;
        LeaseUntil = null;
    }

    private void MustBeRunning()
    {
        if (State != JobState.Running)
        {
            throw new DomainException("The Job is not Running.");
        }
    }
}
