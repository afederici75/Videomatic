namespace Videomatic.Application.Videos.EventHandlers;

internal sealed class LogJobReleasedHandler(ILogger<LogJobReleasedHandler> logger)
    : IDomainEventHandler<JobReleasedEvent>
{
    private readonly ILogger<LogJobReleasedHandler> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public Task Handle(JobReleasedEvent domainEvent, CancellationToken cancellationToken)
    {
        _logger.LogJobReleased(domainEvent.JobId, domainEvent.VideoId);
        return Task.CompletedTask;
    }
}
