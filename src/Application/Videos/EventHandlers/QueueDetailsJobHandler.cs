using Videomatic.Application.Jobs;
using Videomatic.Application.Jobs.Specifications;
using Videomatic.Application.Videos.Commands;

namespace Videomatic.Application.Videos.EventHandlers;

/// <summary>Queues the first Job of an Import, or starts it over when the Video is submitted again.</summary>
internal sealed class QueueDetailsJobHandler(
    IRepository<Video> videos, IRepository<Job> jobs, TimeProvider timeProvider)
    : IDomainEventHandler<VideoSubmittedEvent>
{
    private readonly IRepository<Video> _videos = videos ?? throw new ArgumentNullException(nameof(videos));
    private readonly IRepository<Job> _jobs = jobs ?? throw new ArgumentNullException(nameof(jobs));
    private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

    public async Task<Result> Handle(VideoSubmittedEvent domainEvent, CancellationToken cancellationToken)
    {
        var video = await _videos.GetByIdAsync(domainEvent.VideoId, cancellationToken);
        if (video is not { State: VideoState.Importing })
        {
            return Result.Success();
        }

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var job = await _jobs.FirstOrDefaultAsync(
            new JobOfVideoSpecification(video.Id, nameof(FetchDetailsCommand)), cancellationToken);
        if (job is null)
        {
            await _jobs.AddAsync(
                JobCommands.NewJob(new FetchDetailsCommand(video.Id), video.Id, Lane.Details, now),
                cancellationToken);
        }
        else if (job.State is JobState.Succeeded or JobState.Failed)
        {
            // One still Waiting or Running has yet to do its work, so it is left to do it.
            job.Restart(now);
            await _jobs.UpdateAsync(job, cancellationToken);
        }

        return Result.Success();
    }
}
