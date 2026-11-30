namespace Videomatic.Application.Videos.EventHandlers;

internal sealed class LogJobAttemptFailedHandler(ILogger<LogJobAttemptFailedHandler> logger)
    : IDomainEventHandler<JobAttemptFailedEvent>
{
    private readonly ILogger<LogJobAttemptFailedHandler> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public Task Handle(JobAttemptFailedEvent domainEvent, CancellationToken cancellationToken)
    {
        _logger.LogJobAttemptFailed(domainEvent.JobId, domainEvent.VideoId);
        return Task.CompletedTask;
    }
}
