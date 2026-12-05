namespace Videomatic.Application.Videos.EventHandlers;

internal sealed class LogVideoDeletingHandler(ILogger<LogVideoDeletingHandler> logger)
    : IDomainEventHandler<VideoDeletingEvent>
{
    private readonly ILogger<LogVideoDeletingHandler> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public Task Handle(VideoDeletingEvent domainEvent, CancellationToken cancellationToken)
    {
        Activity.Current.TagVideo(domainEvent.VideoId, domainEvent.ProviderVideoId);
        var video = domainEvent.ProviderVideoId;
        _logger.LogVideoDeleting(domainEvent.VideoId, video.Provider, video.Value);
        return Task.CompletedTask;
    }
}

internal static partial class LogVideoDeletingHandlerLogging
{
    [LoggerMessage(LogLevel.Information, "Video {VideoId} ({Provider} {ProviderVideoId}) is being Deleted")]
    public static partial void LogVideoDeleting(this ILogger logger, VideoId videoId, Provider provider, string providerVideoId);
}
