namespace Videomatic.Application.Videos.EventHandlers;

internal sealed class LogVideoTranscribedHandler(ILogger<LogVideoTranscribedHandler> logger)
    : IDomainEventHandler<VideoTranscribedEvent>
{
    private readonly ILogger<LogVideoTranscribedHandler> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public Task Handle(VideoTranscribedEvent domainEvent, CancellationToken cancellationToken)
    {
        _logger.LogVideoTranscribed(domainEvent.VideoId);
        return Task.CompletedTask;
    }
}
