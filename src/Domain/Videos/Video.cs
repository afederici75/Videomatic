using System.Diagnostics;

namespace Videomatic.Domain.Videos;

/// <summary>An online video this Install has been asked to keep, from the moment its address is submitted.</summary>
[DebuggerDisplay("{ProviderVideoId.Value,nq} {State}")]
public sealed class Video : Entity<VideoId>, IAggregateRoot
{
    public ProviderVideoId ProviderVideoId { get; private set; } = null!;

    public VideoState State { get; private set; }

    /// <summary>Where the Video note is, once the Video has one to lose. A Deleting Video keeps it, to remove the note.</summary>
    public NoteLocation? NoteLocation { get; private set; }

    /// <summary>What the Provider said about the video when the details were fetched; null until then.</summary>
    public VideoDetails? Details { get; private set; }

    /// <summary>Why the Import failed.</summary>
    public string? FailureReason { get; private set; }

    private readonly List<Job> _jobs = [];

    /// <summary>The work on the Video, at most one Job of each kind.</summary>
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
        video.RegisterDomainEvent(() => new VideoImportStartedEvent(video.Id, video.ProviderVideoId));
        return video;
    }

    /// <summary>The person submitted the video again, so its Import starts from the beginning.</summary>
    /// <exception cref="DomainException">The Video is Deleting.</exception>
    public void ImportRestarted(TimeProvider timeProvider)
    {
        var now = timeProvider.GetUtcNow();
        ChangeState(VideoState.Submitted);
        NoteLocation = null;
        FailureReason = null;
        _jobs.Clear();
        AddImportJobs(now);
        RegisterDomainEvent(new VideoImportStartedEvent(Id, ProviderVideoId));
    }

    /// <summary>The details are saved and are in the Video note.</summary>
    /// <exception cref="DomainException">The details or the location is missing, or the details Job is not Running.</exception>
    public void DetailsFetched(VideoDetails details, NoteLocation noteLocation, TimeProvider timeProvider)
    {
        if (details is null)
        {
            throw new DomainException("DetailsFetched requires the details, and none were given.");
        }

        if (noteLocation is null)
        {
            throw new DomainException("DetailsFetched requires the location of the Video note, and none was given.");
        }

        var now = timeProvider.GetUtcNow();
        var detailsJob = GetJob(JobKind.Details);
        detailsJob.MustBeRunning();
        ChangeState(VideoState.DetailsFetched);
        Details = details;
        NoteLocation = noteLocation;
        detailsJob.Succeeded(now);
        GetJob(JobKind.Download).ScheduleNext(now);
        RegisterDomainEvent(new VideoDetailsFetchedEvent(Id, ProviderVideoId));
    }

    /// <summary>The audio is on disk.</summary>
    /// <exception cref="DomainException">The download Job is not Running.</exception>
    public void AudioDownloaded(TimeProvider timeProvider)
    {
        var now = timeProvider.GetUtcNow();
        var download = GetJob(JobKind.Download);
        download.MustBeRunning();
        ChangeState(VideoState.AudioDownloaded);
        download.Succeeded(now);
        GetJob(JobKind.Transcription).ScheduleNext(now);
        RegisterDomainEvent(new AudioDownloadedEvent(Id, ProviderVideoId));
    }

    /// <summary>The Transcript is in the Video note, which finishes the Import.</summary>
    /// <exception cref="DomainException">The transcription Job is not Running.</exception>
    public void Transcribed(TimeProvider timeProvider)
    {
        var now = timeProvider.GetUtcNow();
        var transcription = GetJob(JobKind.Transcription);
        transcription.MustBeRunning();
        ChangeState(VideoState.Ready);
        transcription.Succeeded(now);
        RegisterDomainEvent(new VideoTranscribedEvent(Id, ProviderVideoId));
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
        RegisterDomainEvent(new VideoFailedEvent(Id, ProviderVideoId));
    }

    /// <summary>A Delete is under way. The note location stays, as the Delete has the note to remove.</summary>
    /// <exception cref="DomainException">The Video is already Deleting.</exception>
    public void Deleting(TimeProvider timeProvider)
    {
        var now = timeProvider.GetUtcNow();
        ChangeState(VideoState.Deleting);
        FailureReason = null;
        StopUnfinishedJobs();
        _jobs.Add(Job.Create(JobKind.Delete, now));
        RegisterDomainEvent(new VideoDeletingEvent(Id, ProviderVideoId));
    }

    /// <summary>
    /// The Delete has finished, so the Video is removed in the same save, its Jobs with it. It moves to no state,
    /// as nothing of it is kept: submitting it again imports it as a new Video.
    /// </summary>
    /// <exception cref="DomainException">The delete Job is not Running.</exception>
    public void Deleted()
    {
        GetJob(JobKind.Delete).MustBeRunning();
        _jobs.Clear();
        RegisterDomainEvent(new VideoDeletedEvent(Id, ProviderVideoId, NoteLocation));
    }

    /// <summary>A worker starts an attempt at the Job the Video's state calls for.</summary>
    /// <exception cref="DomainException">The state calls for another Job, or this one cannot be claimed now.</exception>
    public void JobClaimed(JobKind kind, TimeProvider timeProvider)
    {
        var now = timeProvider.GetUtcNow();
        var job = GetJob(kind);
        if (!ClaimableIn.TryGetValue(State, out var claimable) || claimable != kind)
        {
            throw new DomainException($"The {kind} Job given cannot be claimed while the Video is {State}.");
        }

        job.Claimed(now);
        RegisterDomainEvent(new JobClaimedEvent(Id, ProviderVideoId, job.Id));
    }

    /// <summary>The worker is still at it. It files no event.</summary>
    /// <exception cref="DomainException">The Job is not Running.</exception>
    public void JobLeaseRenewed(JobKind kind, TimeProvider timeProvider) =>
        GetJob(kind).LeaseRenewed(timeProvider.GetUtcNow());

    /// <summary>How far the attempt has got. It files no event.</summary>
    /// <exception cref="DomainException">The progress is missing, or the Job is not Running.</exception>
    public void JobProgressReported(JobKind kind, JobProgress progress) =>
        GetJob(kind).ProgressReported(progress);

    /// <summary>The attempt failed. The Job waits for another, or gives up if this was the last.</summary>
    /// <exception cref="DomainException">The error is missing, or the Job is not Running.</exception>
    public void JobAttemptFailed(JobKind kind, string error, TimeProvider timeProvider)
    {
        var job = GetJob(kind);
        job.AttemptFailed(error, timeProvider.GetUtcNow());
        // A Job that gave up files only that.
        RegisterDomainEvent(job.State == JobState.Failed
            ? new JobGaveUpEvent(Id, ProviderVideoId, job.Id)
            : new JobAttemptFailedEvent(Id, ProviderVideoId, job.Id));
    }

    /// <summary>The Job will not be tried again, whatever attempts are left.</summary>
    /// <exception cref="DomainException">The error is missing, or the Job is not Running or is the Delete.</exception>
    public void JobGaveUp(JobKind kind, string error, TimeProvider timeProvider)
    {
        var job = GetJob(kind);
        job.GaveUp(error, timeProvider.GetUtcNow());
        RegisterDomainEvent(new JobGaveUpEvent(Id, ProviderVideoId, job.Id));
    }

    /// <summary>The attempt is handed back unused, as when the app shuts down.</summary>
    /// <param name="kind">Which Job.</param>
    /// <param name="message">Why it waits, if the person should be told.</param>
    /// <param name="timeProvider">The clock.</param>
    /// <exception cref="DomainException">The Job is not Running.</exception>
    public void JobReleased(JobKind kind, string? message, TimeProvider timeProvider)
    {
        var job = GetJob(kind);
        job.Released(message, timeProvider.GetUtcNow());
        RegisterDomainEvent(new JobReleasedEvent(Id, ProviderVideoId, job.Id));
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
        };

    private void ChangeState(VideoState target)
    {
        if (!AllowedFrom[target].Contains(State))
        {
            throw new DomainException($"A Video cannot go from {State} to {target}.");
        }

        State = target;
    }

    private Job GetJob(JobKind kind) => _jobs.SingleOrDefault(job => job.Kind == kind)
        ?? throw new DomainException($"The Video has no {kind} Job, which is the one given.");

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
