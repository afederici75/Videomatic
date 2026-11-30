namespace Videomatic.Application.Videos.EventHandlers;

internal sealed class LogAudioDownloadedHandler(ILogger<LogAudioDownloadedHandler> logger)
    : IDomainEventHandler<AudioDownloadedEvent>
{
    private readonly ILogger<LogAudioDownloadedHandler> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public Task Handle(AudioDownloadedEvent domainEvent, CancellationToken cancellationToken)
    {
        _logger.LogAudioDownloaded(domainEvent.VideoId);
        return Task.CompletedTask;
    }
}
