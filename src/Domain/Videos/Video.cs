using System.Diagnostics;

namespace Videomatic.Domain.Videos;

/// <summary>An online video this Install has been asked to keep, from the moment its address is submitted.</summary>
[DebuggerDisplay("{ProviderVideoId.Value,nq} {State}")]
public sealed class Video : Entity<VideoId>, IAggregateRoot
{
    public ProviderVideoId ProviderVideoId { get; private set; } = null!;

    public VideoState State { get; private set; }

    /// <summary>Where the Video note is, once the Video has one to lose. A Deleted Video keeps where it was.</summary>
    public NoteLocation? NoteLocation { get; private set; }

    /// <summary>Why the Import failed.</summary>
    public string? FailureReason { get; private set; }

    /// <summary>
    /// How many times the Video has changed, progress and lease renewals aside. The database refuses to save
    /// a Video whose version is no longer the one it was loaded with.
    /// </summary>
    public int Version { get; private set; }

    private readonly List<Job> _jobs = [];

    /// <summary>The work on the Video, at most one Job of each kind. A Deleted Video has none.</summary>
    public IReadOnlyList<Job> Jobs => _jobs.AsReadOnly();

    /// <exception cref="DomainException">The Provider's ID is missing.</exception>
    public static Video Create(ProviderVideoId providerVideoId, TimeProvider timeProvider)
    {
        if (providerVideoId is null)
        {
            throw new DomainException("A Video cannot be created without the Provider's ID, and none was given.");
        }

        var video = new Video
        {
            ProviderVideoId = providerVideoId,
            State = VideoState.Submitted,
        };
        video.AddImportJobs(timeProvider.GetUtcNow());
        video.RegisterDomainEvent(new VideoCreatedEvent(video));
        return video;
    }

    /// <summary>The person submitted the video again, so its Import starts from the beginning.</summary>
    /// <exception cref="DomainException">The Video is Deleting.</exception>
    public void Submitted(TimeProvider timeProvider)
    {
        var now = timeProvider.GetUtcNow();
        ChangeState(VideoState.Submitted);
        NoteLocation = null;
        FailureReason = null;
        _jobs.Clear();
        AddImportJobs(now);
        Changed(new VideoSubmittedEvent(Id));
    }

    /// <summary>The details are in the Video note.</summary>
    /// <exception cref="DomainException">The location is missing, or the details Job is not Running.</exception>
    public void DetailsFetched(NoteLocation noteLocation, TimeProvider timeProvider)
    {
        if (noteLocation is null)
        {
            throw new DomainException("DetailsFetched requires the location of the Video note, and none was given.");
        }

        var now = timeProvider.GetUtcNow();
        var job = RunningJob(JobKind.Details);
        ChangeState(VideoState.DetailsFetched);
        NoteLocation = noteLocation;
        job.Succeeded(now);
        JobOfKind(JobKind.Download).BecameNext(now);
        Changed(new VideoDetailsFetchedEvent(Id));
    }

    /// <summary>The audio is on disk.</summary>
    /// <exception cref="DomainException">The download Job is not Running.</exception>
    public void AudioDownloaded(TimeProvider timeProvider)
    {
        var now = timeProvider.GetUtcNow();
        var job = RunningJob(JobKind.Download);
        ChangeState(VideoState.AudioDownloaded);
        job.Succeeded(now);
        JobOfKind(JobKind.Transcription).BecameNext(now);
        Changed(new AudioDownloadedEvent(Id));
    }

    /// <summary>The Transcript is in the Video note, which finishes the Import.</summary>
    /// <exception cref="DomainException">The transcription Job is not Running.</exception>
    public void Transcribed(TimeProvider timeProvider)
    {
        var now = timeProvider.GetUtcNow();
        var job = RunningJob(JobKind.Transcription);
        ChangeState(VideoState.Ready);
        job.Succeeded(now);
        Changed(new VideoTranscribedEvent(Id));
    }

    /// <summary>The Import has stopped on its own, for the reason its Failed Job gives.</summary>
    /// <exception cref="DomainException">No Job has given up, or no Import is under way.</exception>
    public void Failed()
    {
        var failed = _jobs.SingleOrDefault(job => job.State == JobState.Failed)
            ?? throw new DomainException("The Video given to fail has no Job that gave up.");
        ChangeState(VideoState.Failed);
        FailureReason = failed.LastError;
        NoteLocation = null;
        StopUnfinishedJobs();
        Changed(new VideoFailedEvent(Id));
    }

    /// <summary>A Delete is under way. The note location stays, as the Delete has the note to remove.</summary>
    /// <exception cref="DomainException">The Video is already Deleting or Deleted.</exception>
    public void Deleting(TimeProvider timeProvider)
    {
        var now = timeProvider.GetUtcNow();
        ChangeState(VideoState.Deleting);
        FailureReason = null;
        StopUnfinishedJobs();
        _jobs.Add(Job.Create(JobKind.Delete, now));
        Changed(new VideoDeletingEvent(Id));
    }

    /// <summary>The Delete has finished.</summary>
    /// <exception cref="DomainException">The delete Job is not Running.</exception>
    public void Deleted()
    {
        RunningJob(JobKind.Delete);
        ChangeState(VideoState.Deleted);
        _jobs.Clear();
        Changed(new VideoDeletedEvent(this));
    }

    /// <summary>A worker starts an attempt at the Job the Video's state calls for.</summary>
    /// <exception cref="DomainException">The state calls for another Job, or this one cannot be claimed now.</exception>
    public void JobClaimed(JobKind kind, TimeProvider timeProvider)
    {
        var now = timeProvider.GetUtcNow();
        var job = JobOfKind(kind);
        if (!ClaimableIn.TryGetValue(State, out var claimable) || claimable != kind)
        {
            throw new DomainException($"The {kind} Job given cannot be claimed while the Video is {State}.");
        }

        job.Claimed(now);
        Changed(new JobClaimedEvent(Id, job.Id));
    }

    /// <summary>The worker is still at it. It files no event.</summary>
    /// <exception cref="DomainException">The Job is not Running.</exception>
    public void JobLeaseRenewed(JobKind kind, TimeProvider timeProvider) =>
        JobOfKind(kind).LeaseRenewed(timeProvider.GetUtcNow());

    /// <summary>How far the attempt has got. It files no event.</summary>
    /// <exception cref="DomainException">The progress is missing, or the Job is not Running.</exception>
    public void JobProgressReported(JobKind kind, JobProgress progress) =>
        JobOfKind(kind).ProgressReported(progress);

    /// <summary>The attempt failed. The Job waits for another, or gives up if this was the last.</summary>
    /// <exception cref="DomainException">The error is missing, or the Job is not Running.</exception>
    public void JobAttemptFailed(JobKind kind, string error, TimeProvider timeProvider)
    {
        var job = JobOfKind(kind);
        job.AttemptFailed(error, timeProvider.GetUtcNow());
        // A Job that gave up files only that.
        Changed(job.State == JobState.Failed
            ? new JobGaveUpEvent(Id, job.Id)
            : new JobAttemptFailedEvent(Id, job.Id));
    }

    /// <summary>The Job will not be tried again, whatever attempts are left.</summary>
    /// <exception cref="DomainException">The error is missing, or the Job is not Running or is the Delete.</exception>
    public void JobGaveUp(JobKind kind, string error, TimeProvider timeProvider)
    {
        var job = JobOfKind(kind);
        job.GaveUp(error, timeProvider.GetUtcNow());
        Changed(new JobGaveUpEvent(Id, job.Id));
    }

    /// <summary>The attempt is handed back unused, as when the app shuts down.</summary>
    /// <param name="kind">Which Job.</param>
    /// <param name="message">Why it waits, if the person should be told.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <exception cref="DomainException">The Job is not Running.</exception>
    public void JobReleased(JobKind kind, string? message, TimeProvider timeProvider)
    {
        var job = JobOfKind(kind);
        job.Released(message, timeProvider.GetUtcNow());
        Changed(new JobReleasedEvent(Id, job.Id));
    }

    private static readonly IReadOnlyList<JobKind> ImportKinds =
        [JobKind.Details, JobKind.Download, JobKind.Transcription];

    // The one kind of Job a worker may claim in each state. A state that is not listed calls for none.
    private static readonly IReadOnlyDictionary<VideoState, JobKind> ClaimableIn =
        new Dictionary<VideoState, JobKind>
        {
            [VideoState.Submitted] = JobKind.Details,
            [VideoState.DetailsFetched] = JobKind.Download,
            [VideoState.AudioDownloaded] = JobKind.Transcription,
            [VideoState.Deleting] = JobKind.Delete,
        };

    // Each state, and the states it can be entered from. Only ChangeState reads it.
    private static readonly IReadOnlyDictionary<VideoState, IReadOnlyList<VideoState>> AllowedFrom =
        new Dictionary<VideoState, IReadOnlyList<VideoState>>
        {
            [VideoState.Submitted] =
            [
                VideoState.Submitted,
                VideoState.DetailsFetched,
                VideoState.AudioDownloaded,
                VideoState.Ready,
                VideoState.Failed,
                VideoState.Deleted,
            ],
            [VideoState.DetailsFetched] = [VideoState.Submitted],
            [VideoState.AudioDownloaded] = [VideoState.DetailsFetched],
            [VideoState.Ready] = [VideoState.AudioDownloaded],
            [VideoState.Failed] = [VideoState.Submitted, VideoState.DetailsFetched, VideoState.AudioDownloaded],
            [VideoState.Deleting] =
            [
                VideoState.Submitted,
                VideoState.DetailsFetched,
                VideoState.AudioDownloaded,
                VideoState.Ready,
                VideoState.Failed,
            ],
            [VideoState.Deleted] = [VideoState.Deleting],
        };

    private void ChangeState(VideoState target)
    {
        if (!AllowedFrom[target].Contains(State))
        {
            throw new DomainException($"A Video cannot go from {State} to {target}.");
        }

        State = target;
    }

    // How every change after Create ends, so that none can be saved over one made meanwhile. A progress
    // report and a lease renewal do not come here: they must never make a result or a Delete be refused.
    private void Changed(IDomainEvent domainEvent)
    {
        Version++;
        RegisterDomainEvent(domainEvent);
    }

    private Job JobOfKind(JobKind kind) => _jobs.SingleOrDefault(job => job.Kind == kind)
        ?? throw new DomainException($"The Video has no {kind} Job, which is the one given.");

    // The change about to be made is the result of that Job's attempt.
    private Job RunningJob(JobKind kind)
    {
        var job = JobOfKind(kind);
        job.MustBeRunning();
        return job;
    }

    private void StopUnfinishedJobs()
    {
        foreach (var job in _jobs.Where(job => job.State is JobState.Waiting or JobState.Running))
        {
            job.Stopped();
        }
    }

    private void AddImportJobs(DateTimeOffset now) =>
        _jobs.AddRange(ImportKinds.Select(kind => Job.Create(kind, now)));

    // Required by Entity Framework.
    private Video()
    {
    }
}
