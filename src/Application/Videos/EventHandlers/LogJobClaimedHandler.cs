namespace Videomatic.Application.Videos.EventHandlers;

internal sealed class LogJobClaimedHandler(ILogger<LogJobClaimedHandler> logger)
    : IDomainEventHandler<JobClaimedEvent>
{
    private readonly ILogger<LogJobClaimedHandler> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public Task Handle(JobClaimedEvent domainEvent, CancellationToken cancellationToken)
    {
        _logger.LogJobClaimed(domainEvent.JobId, domainEvent.VideoId);
        return Task.CompletedTask;
    }
}
