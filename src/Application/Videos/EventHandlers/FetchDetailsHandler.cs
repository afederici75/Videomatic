namespace Videomatic.Application.Videos.EventHandlers;

/// <summary>
/// Asks the Provider about a new Video, or one submitted again, and puts what it says in a new Video note. Runs
/// in the network lane.
/// A failed attempt is recorded on the details Job, which waits for the next or gives up. A Video that is
/// Deleted meanwhile stops the work, and the note it made is removed.
/// </summary>
internal sealed partial class FetchDetailsHandler(
    IRepository<Video> videos, IVideoProvider provider, IVault vault, TimeProvider timeProvider,
    ILogger<FetchDetailsHandler> logger)
    : IDomainEventHandler<VideoCreatedEvent>, IDomainEventHandler<VideoImportRestartedEvent>
{
    private readonly IRepository<Video> _videos = videos ?? throw new ArgumentNullException(nameof(videos));
    private readonly IVideoProvider _provider = provider ?? throw new ArgumentNullException(nameof(provider));
    private readonly IVault _vault = vault ?? throw new ArgumentNullException(nameof(vault));
    private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    private readonly ILogger<FetchDetailsHandler> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public Task Handle(VideoCreatedEvent domainEvent, CancellationToken cancellationToken) =>
        FetchAsync(domainEvent.VideoId, domainEvent.ProviderVideoId, cancellationToken);

    public Task Handle(VideoImportRestartedEvent domainEvent, CancellationToken cancellationToken) =>
        FetchAsync(domainEvent.VideoId, domainEvent.ProviderVideoId, cancellationToken);

    private async Task FetchAsync(VideoId videoId, ProviderVideoId providerVideoId, CancellationToken cancellationToken)
    {
        Activity.Current.TagVideo(videoId, providerVideoId);
        var video = await _videos.GetByIdAsync(videoId, cancellationToken);
        if (video is not { State: VideoState.Submitted })
        {
            // Deleted, Deleting, failed, or its details already fetched by an earlier run.
            LogDetailsNotNeeded(videoId, video?.State);
            return;
        }

        var job = video.Jobs.Single(candidate => candidate.Kind == JobKind.Details);
        var now = _timeProvider.GetUtcNow();
        if (job.State == JobState.Running && now < job.LeaseUntil)
        {
            // Held by an attempt that may still be at work, or that died and whose lease has yet to run out.
            // The lane hands this event out again once the lease has.
            LogJobStillHeld(videoId, job.LeaseUntil);
            return;
        }

        if (job.State == JobState.Waiting && now < job.EarliestStart)
        {
            LogJobNotDueYet(videoId, job.EarliestStart);
            return;
        }

        if (job.State == JobState.Running && !job.HasAttemptsLeft)
        {
            // The last attempt began and its worker is gone, so there is nothing left to try.
            video.JobGaveUp(JobKind.Details, LastAttemptLost, _timeProvider);
            await _videos.UpdateAsync(video, cancellationToken);
            LogAttemptFailed(videoId, givenUp: true, LastAttemptLost);
            return;
        }

        // Saved before any work starts, so that a Delete can find the Job running and stop it.
        video.JobClaimed(JobKind.Details, _timeProvider);
        await _videos.UpdateAsync(video, cancellationToken);
        Activity.Current.TagJob(video.Jobs.Single(job => job.Kind == JobKind.Details));

        var details = await _provider.FetchDetailsAsync(video.ProviderVideoId, cancellationToken);
        if (!details.IsSuccessful())
        {
            await RecordFailureAsync(video, details.IsInvalid(), details.RefusalMessage(), cancellationToken);
            return;
        }

        var note = await _vault.CreateNoteAsync(video.ProviderVideoId, details.Value, cancellationToken);
        if (!note.IsSuccessful())
        {
            await RecordFailureAsync(video, lasting: false, note.RefusalMessage(), cancellationToken);
            return;
        }

        await SaveDetailsFetchedAsync(video, note.Value, cancellationToken);
    }

    // The note is not wanted if the Video cannot keep it: it was Deleted meanwhile, or this was stopped.
    private async Task SaveDetailsFetchedAsync(Video video, NoteLocation note, CancellationToken cancellationToken)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            video.DetailsFetched(note, _timeProvider);
            await _videos.UpdateAsync(video, cancellationToken);
        }
        catch
        {
            // Not cancellable: it must happen, and the work it undoes has been done.
            await _vault.RemoveNoteAsync(note, CancellationToken.None);
            throw;
        }
    }

    // A refusal that will last, such as a private video, gives up at once; anything else is tried again.
    private async Task RecordFailureAsync(
        Video video, bool lasting, string error, CancellationToken cancellationToken)
    {
        if (lasting)
        {
            video.JobGaveUp(JobKind.Details, error, _timeProvider);
        }
        else
        {
            video.JobAttemptFailed(JobKind.Details, error, _timeProvider);
        }

        await _videos.UpdateAsync(video, cancellationToken);
        LogAttemptFailed(video.Id, lasting, error);
    }

    private const string LastAttemptLost = "The app stopped during the last attempt.";

    [LoggerMessage(LogLevel.Information, "The details Job of Video {VideoId} is still held until {LeaseUntil}")]
    private partial void LogJobStillHeld(VideoId videoId, DateTimeOffset? leaseUntil);

    [LoggerMessage(LogLevel.Information, "The details Job of Video {VideoId} is not due until {EarliestStart}")]
    private partial void LogJobNotDueYet(VideoId videoId, DateTimeOffset earliestStart);

    [LoggerMessage(LogLevel.Information, "The details of Video {VideoId} are not needed, as it is {State}")]
    private partial void LogDetailsNotNeeded(VideoId videoId, VideoState? state);

    [LoggerMessage(LogLevel.Warning, "The details of Video {VideoId} could not be fetched (given up: {GivenUp}): {Error}")]
    private partial void LogAttemptFailed(VideoId videoId, bool givenUp, string error);
}
