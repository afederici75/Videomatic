namespace Videomatic.Application.Videos.EventHandlers;

internal sealed class LogJobClaimedHandler(ILogger<LogJobClaimedHandler> logger)
    : IDomainEventHandler<JobClaimedEvent>
{
    private readonly ILogger<LogJobClaimedHandler> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public Task Handle(JobClaimedEvent domainEvent, CancellationToken cancellationToken)
    {
        Activity.Current.TagVideo(domainEvent.VideoId, domainEvent.ProviderVideoId);
        Activity.Current.TagJob(domainEvent.JobId);
        var video = domainEvent.ProviderVideoId;
        _logger.LogJobClaimed(domainEvent.JobId, domainEvent.VideoId, video.Provider, video.Value);
        return Task.CompletedTask;
    }
}

internal static partial class LogJobClaimedHandlerLogging
{
    [LoggerMessage(LogLevel.Information, "Job {JobId} of Video {VideoId} ({Provider} {ProviderVideoId}) started an attempt")]
    public static partial void LogJobClaimed(this ILogger logger, JobId jobId, VideoId videoId, Provider provider, string providerVideoId);
}
