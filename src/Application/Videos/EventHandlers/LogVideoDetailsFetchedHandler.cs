namespace Videomatic.Application.Videos.EventHandlers;

internal sealed class LogVideoDetailsFetchedHandler(ILogger<LogVideoDetailsFetchedHandler> logger)
    : IDomainEventHandler<VideoDetailsFetchedEvent>
{
    private readonly ILogger<LogVideoDetailsFetchedHandler> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public Task Handle(VideoDetailsFetchedEvent domainEvent, CancellationToken cancellationToken)
    {
        _logger.LogVideoDetailsFetched(domainEvent.VideoId);
        return Task.CompletedTask;
    }
}
