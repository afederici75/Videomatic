namespace Videomatic.Application.Videos.EventHandlers;

internal sealed class LogVideoFailedHandler(ILogger<LogVideoFailedHandler> logger)
    : IDomainEventHandler<VideoFailedEvent>
{
    private readonly ILogger<LogVideoFailedHandler> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public Task Handle(VideoFailedEvent domainEvent, CancellationToken cancellationToken)
    {
        _logger.LogVideoFailed(domainEvent.VideoId);
        return Task.CompletedTask;
    }
}
