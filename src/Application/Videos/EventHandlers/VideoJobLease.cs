namespace Videomatic.Application.Videos.EventHandlers;

/// <summary>
/// Looks after the lease of the Job a slow handler is doing for a Video. A Job that is no longer Running, as a
/// Delete stopped it, means the work is no longer wanted. It also says when the Job is next to be tried, and
/// hands it back when the app shuts down.
/// </summary>
internal sealed class VideoJobLease(IRepository<Video> videos, TimeProvider timeProvider) : IHandlingLease
{
    private readonly IRepository<Video> _videos = videos ?? throw new ArgumentNullException(nameof(videos));
    private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

    public async Task<bool> RenewAsync(IDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        if (VideoIdOf(domainEvent) is not { } id)
        {
            return true;
        }

        var video = await _videos.GetByIdAsync(id, cancellationToken);
        if (video?.Jobs.SingleOrDefault(job => job.Kind == JobKind.Details) is not { State: JobState.Running })
        {
            return false;
        }

        video.JobLeaseRenewed(JobKind.Details, _timeProvider);
        await _videos.UpdateAsync(video, cancellationToken);
        return true;
    }

    public async Task<DateTimeOffset?> NextStartAsync(IDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        if (VideoIdOf(domainEvent) is not { } id)
        {
            return null;
        }

        // Only a Submitted Video still needs its details. A Waiting Job that has had no attempt is not waiting
        // for this event's handler, which would have claimed it, so it is left. A Job that is Running is held by
        // a lease that has yet to run out, for the handler claims it at once otherwise.
        var video = await _videos.GetByIdAsync(id, cancellationToken);
        var details = video?.Jobs.SingleOrDefault(job => job.Kind == JobKind.Details);
        return video is { State: VideoState.Submitted }
            ? details switch
            {
                { State: JobState.Waiting, Attempts: > 0 } => details.EarliestStart,
                { State: JobState.Running } => details.LeaseUntil,
                _ => null,
            }
            : null;
    }

    public async Task ReleaseAsync(IDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        if (VideoIdOf(domainEvent) is not { } id)
        {
            return;
        }

        var video = await _videos.GetByIdAsync(id, cancellationToken);
        if (video?.Jobs.SingleOrDefault(job => job.Kind == JobKind.Details) is not { State: JobState.Running })
        {
            return;
        }

        video.JobReleased(JobKind.Details, message: null, _timeProvider);
        await _videos.UpdateAsync(video, cancellationToken);
    }

    private static VideoId? VideoIdOf(IDomainEvent domainEvent) => domainEvent switch
    {
        VideoCreatedEvent created => created.VideoId,
        VideoImportRestartedEvent restarted => restarted.VideoId,
        _ => null,
    };
}
