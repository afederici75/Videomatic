namespace Videomatic.Application.Videos.EventHandlers;

internal sealed class LogJobClaimedHandler(ILogger<LogJobClaimedHandler> logger)
    : IDomainEventHandler<JobClaimedEvent>
{
    private readonly ILogger<LogJobClaimedHandler> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public Task Handle(JobClaimedEvent domainEvent, CancellationToken cancellationToken)
    {
        Activity.Current.TagVideo(domainEvent.VideoId, domainEvent.ProviderVideoId);
        Activity.Current.TagJob(domainEvent.JobId);
        var video = domainEvent.ProviderVideoId;
        _logger.LogJobClaimed(domainEvent.JobId, domainEvent.VideoId, video.Provider, video.Value);
        return Task.CompletedTask;
    }
}
