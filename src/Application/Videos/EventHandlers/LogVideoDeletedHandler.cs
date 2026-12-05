namespace Videomatic.Application.Videos.EventHandlers;

internal sealed class LogVideoDeletedHandler(ILogger<LogVideoDeletedHandler> logger)
    : IDomainEventHandler<VideoDeletedEvent>
{
    private readonly ILogger<LogVideoDeletedHandler> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public Task Handle(VideoDeletedEvent domainEvent, CancellationToken cancellationToken)
    {
        Activity.Current.TagVideo(domainEvent.VideoId, domainEvent.ProviderVideoId);
        var video = domainEvent.ProviderVideoId;
        _logger.LogVideoDeleted(domainEvent.VideoId, video.Provider, video.Value);
        return Task.CompletedTask;
    }
}

internal static partial class LogVideoDeletedHandlerLogging
{
    [LoggerMessage(LogLevel.Information, "Video {VideoId} ({Provider} {ProviderVideoId}) was Deleted")]
    public static partial void LogVideoDeleted(this ILogger logger, VideoId videoId, Provider provider, string providerVideoId);
}
