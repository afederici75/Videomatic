namespace Videomatic.Application.Videos.EventHandlers;

internal sealed class LogJobGaveUpHandler(ILogger<LogJobGaveUpHandler> logger)
    : IDomainEventHandler<JobGaveUpEvent>
{
    private readonly ILogger<LogJobGaveUpHandler> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public Task Handle(JobGaveUpEvent domainEvent, CancellationToken cancellationToken)
    {
        var video = domainEvent.ProviderVideoId;
        _logger.LogJobGaveUp(domainEvent.JobId, domainEvent.VideoId, video.Provider, video.Value);
        return Task.CompletedTask;
    }
}
