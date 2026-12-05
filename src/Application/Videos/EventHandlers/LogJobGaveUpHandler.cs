namespace Videomatic.Application.Videos.EventHandlers;

internal sealed class LogJobGaveUpHandler(ILogger<LogJobGaveUpHandler> logger)
    : IDomainEventHandler<JobGaveUpEvent>
{
    private readonly ILogger<LogJobGaveUpHandler> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public Task Handle(JobGaveUpEvent domainEvent, CancellationToken cancellationToken)
    {
        Activity.Current.TagVideo(domainEvent.VideoId, domainEvent.ProviderVideoId);
        Activity.Current.TagJob(domainEvent.JobId);
        var video = domainEvent.ProviderVideoId;
        _logger.LogJobGaveUp(domainEvent.JobId, domainEvent.VideoId, video.Provider, video.Value);
        return Task.CompletedTask;
    }
}

internal static partial class LogJobGaveUpHandlerLogging
{
    [LoggerMessage(LogLevel.Information, "Job {JobId} of Video {VideoId} ({Provider} {ProviderVideoId}) gave up")]
    public static partial void LogJobGaveUp(this ILogger logger, JobId jobId, VideoId videoId, Provider provider, string providerVideoId);
}
