namespace Videomatic.Application.Videos.EventHandlers;

internal sealed class LogVideoDeletedHandler(ILogger<LogVideoDeletedHandler> logger)
    : IDomainEventHandler<VideoDeletedEvent>
{
    private readonly ILogger<LogVideoDeletedHandler> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public Task Handle(VideoDeletedEvent domainEvent, CancellationToken cancellationToken)
    {
        _logger.LogVideoDeleted(domainEvent.VideoId);
        return Task.CompletedTask;
    }
}
