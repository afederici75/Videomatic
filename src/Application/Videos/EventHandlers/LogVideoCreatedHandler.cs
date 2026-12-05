namespace Videomatic.Application.Videos.EventHandlers;

internal sealed class LogVideoCreatedHandler(ILogger<LogVideoCreatedHandler> logger)
    : IDomainEventHandler<VideoCreatedEvent>
{
    private readonly ILogger<LogVideoCreatedHandler> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public Task Handle(VideoCreatedEvent domainEvent, CancellationToken cancellationToken)
    {
        Activity.Current.TagVideo(domainEvent.VideoId, domainEvent.ProviderVideoId);
        var video = domainEvent.ProviderVideoId;
        _logger.LogVideoCreated(domainEvent.VideoId, video.Provider, video.Value);
        return Task.CompletedTask;
    }
}

internal static partial class LogVideoCreatedHandlerLogging
{
    [LoggerMessage(LogLevel.Information, "Video {VideoId} ({Provider} {ProviderVideoId}) was created")]
    public static partial void LogVideoCreated(this ILogger logger, VideoId videoId, Provider provider, string providerVideoId);
}
