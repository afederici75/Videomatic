namespace Videomatic.Application.Videos.EventHandlers;

internal sealed class LogVideoSubmittedHandler(ILogger<LogVideoSubmittedHandler> logger)
    : IDomainEventHandler<VideoSubmittedEvent>
{
    private readonly ILogger<LogVideoSubmittedHandler> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public Task Handle(VideoSubmittedEvent domainEvent, CancellationToken cancellationToken)
    {
        Activity.Current.TagVideo(domainEvent.VideoId, domainEvent.ProviderVideoId);
        var video = domainEvent.ProviderVideoId;
        _logger.LogVideoSubmitted(domainEvent.VideoId, video.Provider, video.Value);
        return Task.CompletedTask;
    }
}
