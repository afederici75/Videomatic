namespace Videomatic.Application.Videos.EventHandlers;

internal sealed class LogVideoTranscribedHandler(ILogger<LogVideoTranscribedHandler> logger)
    : IDomainEventHandler<VideoTranscribedEvent>
{
    private readonly ILogger<LogVideoTranscribedHandler> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public Task Handle(VideoTranscribedEvent domainEvent, CancellationToken cancellationToken)
    {
        Activity.Current.TagVideo(domainEvent.VideoId, domainEvent.ProviderVideoId);
        var video = domainEvent.ProviderVideoId;
        _logger.LogVideoTranscribed(domainEvent.VideoId, video.Provider, video.Value);
        return Task.CompletedTask;
    }
}

internal static partial class LogVideoTranscribedHandlerLogging
{
    [LoggerMessage(LogLevel.Information, "Video {VideoId} ({Provider} {ProviderVideoId}) has its Transcript")]
    public static partial void LogVideoTranscribed(this ILogger logger, VideoId videoId, Provider provider, string providerVideoId);
}
