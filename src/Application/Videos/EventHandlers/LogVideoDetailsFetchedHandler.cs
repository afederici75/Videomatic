namespace Videomatic.Application.Videos.EventHandlers;

internal sealed class LogVideoDetailsFetchedHandler(ILogger<LogVideoDetailsFetchedHandler> logger)
    : IDomainEventHandler<VideoDetailsFetchedEvent>
{
    private readonly ILogger<LogVideoDetailsFetchedHandler> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public Task Handle(VideoDetailsFetchedEvent domainEvent, CancellationToken cancellationToken)
    {
        Activity.Current.TagVideo(domainEvent.VideoId, domainEvent.ProviderVideoId);
        var video = domainEvent.ProviderVideoId;
        _logger.LogVideoDetailsFetched(domainEvent.VideoId, video.Provider, video.Value);
        return Task.CompletedTask;
    }
}

internal static partial class LogVideoDetailsFetchedHandlerLogging
{
    [LoggerMessage(LogLevel.Information, "Video {VideoId} ({Provider} {ProviderVideoId}) has its details")]
    public static partial void LogVideoDetailsFetched(this ILogger logger, VideoId videoId, Provider provider, string providerVideoId);
}
