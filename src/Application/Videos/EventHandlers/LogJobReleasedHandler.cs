namespace Videomatic.Application.Videos.EventHandlers;

internal sealed class LogJobReleasedHandler(ILogger<LogJobReleasedHandler> logger)
    : IDomainEventHandler<JobReleasedEvent>
{
    private readonly ILogger<LogJobReleasedHandler> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public Task Handle(JobReleasedEvent domainEvent, CancellationToken cancellationToken)
    {
        Activity.Current.TagVideo(domainEvent.VideoId, domainEvent.ProviderVideoId);
        Activity.Current.TagJob(domainEvent.JobId);
        var video = domainEvent.ProviderVideoId;
        _logger.LogJobReleased(domainEvent.JobId, domainEvent.VideoId, video.Provider, video.Value);
        return Task.CompletedTask;
    }
}

internal static partial class LogJobReleasedHandlerLogging
{
    [LoggerMessage(LogLevel.Information, "Job {JobId} of Video {VideoId} ({Provider} {ProviderVideoId}) was released")]
    public static partial void LogJobReleased(this ILogger logger, JobId jobId, VideoId videoId, Provider provider, string providerVideoId);
}
