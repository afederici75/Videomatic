namespace Videomatic.Application.Videos.EventHandlers;

/// <summary>
/// Looks after the lease of the Job a slow handler is doing for a Video. A Job that is no longer Running, as a
/// Delete stopped it, means the work is no longer wanted.
/// </summary>
internal sealed class VideoJobLease(IRepository<Video> videos, TimeProvider timeProvider) : IHandlingLease
{
    private readonly IRepository<Video> _videos = videos ?? throw new ArgumentNullException(nameof(videos));
    private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

    public async Task<bool> RenewAsync(IDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        var videoId = domainEvent switch
        {
            VideoCreatedEvent created => created.VideoId,
            VideoSubmittedEvent submitted => submitted.VideoId,
            _ => (VideoId?)null,
        };
        if (videoId is not { } id)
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
}
