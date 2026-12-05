namespace Videomatic.Application.Videos.EventHandlers;

internal sealed class LogJobAttemptFailedHandler(ILogger<LogJobAttemptFailedHandler> logger)
    : IDomainEventHandler<JobAttemptFailedEvent>
{
    private readonly ILogger<LogJobAttemptFailedHandler> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public Task Handle(JobAttemptFailedEvent domainEvent, CancellationToken cancellationToken)
    {
        Activity.Current.TagVideo(domainEvent.VideoId, domainEvent.ProviderVideoId);
        Activity.Current.TagJob(domainEvent.JobId);
        var video = domainEvent.ProviderVideoId;
        _logger.LogJobAttemptFailed(domainEvent.JobId, domainEvent.VideoId, video.Provider, video.Value);
        return Task.CompletedTask;
    }
}

internal static partial class LogJobAttemptFailedHandlerLogging
{
    [LoggerMessage(LogLevel.Information, "Job {JobId} of Video {VideoId} ({Provider} {ProviderVideoId}) failed an attempt")]
    public static partial void LogJobAttemptFailed(this ILogger logger, JobId jobId, VideoId videoId, Provider provider, string providerVideoId);
}
