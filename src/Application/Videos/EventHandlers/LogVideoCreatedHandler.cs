namespace Videomatic.Application.Videos.EventHandlers;

internal sealed class LogVideoCreatedHandler(ILogger<LogVideoCreatedHandler> logger)
    : IDomainEventHandler<VideoCreatedEvent>
{
    private readonly ILogger<LogVideoCreatedHandler> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public Task Handle(VideoCreatedEvent domainEvent, CancellationToken cancellationToken)
    {
        _logger.LogVideoCreated(domainEvent.VideoId);
        return Task.CompletedTask;
    }
}
