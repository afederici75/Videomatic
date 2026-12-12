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
        if (video?.DetailsJob() is not { State: JobState.Running })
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

        // Only a Submitted Video still needs its details. A Job not yet claimed is not waiting for this event's
        // handler, which would have claimed it, so it has no next start.
        var video = await _videos.GetByIdAsync(id, cancellationToken);
        return video is { State: VideoState.Submitted } ? video.DetailsJob()?.NextStart() : null;
    }

    public async Task ReleaseAsync(IDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        if (VideoIdOf(domainEvent) is not { } id)
        {
            return;
        }

        var video = await _videos.GetByIdAsync(id, cancellationToken);
        if (video?.DetailsJob() is not { State: JobState.Running })
        {
            return;
        }

        video.JobReleased(JobKind.Details, message: null, _timeProvider);
        await _videos.UpdateAsync(video, cancellationToken);
    }

    private static VideoId? VideoIdOf(IDomainEvent domainEvent) => domainEvent switch
    {
        VideoImportStartedEvent started => started.VideoId,
        _ => null,
    };
}
