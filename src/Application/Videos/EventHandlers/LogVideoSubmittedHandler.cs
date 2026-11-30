namespace Videomatic.Application.Videos.EventHandlers;

internal sealed class LogVideoSubmittedHandler(ILogger<LogVideoSubmittedHandler> logger)
    : IDomainEventHandler<VideoSubmittedEvent>
{
    private readonly ILogger<LogVideoSubmittedHandler> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public Task Handle(VideoSubmittedEvent domainEvent, CancellationToken cancellationToken)
    {
        _logger.LogVideoSubmitted(domainEvent.VideoId);
        return Task.CompletedTask;
    }
}
