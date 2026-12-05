namespace Videomatic.Application.Videos.EventHandlers;

internal sealed class LogVideoFailedHandler(ILogger<LogVideoFailedHandler> logger)
    : IDomainEventHandler<VideoFailedEvent>
{
    private readonly ILogger<LogVideoFailedHandler> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public Task Handle(VideoFailedEvent domainEvent, CancellationToken cancellationToken)
    {
        Activity.Current.TagVideo(domainEvent.VideoId, domainEvent.ProviderVideoId);
        var video = domainEvent.ProviderVideoId;
        _logger.LogVideoFailed(domainEvent.VideoId, video.Provider, video.Value);
        return Task.CompletedTask;
    }
}
