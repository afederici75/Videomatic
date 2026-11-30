namespace Videomatic.SharedKernel.Events;

/// <summary>Gives an event to its handlers.</summary>
public interface IDomainEventPublisher
{
    Task PublishAsync(IDomainEvent domainEvent, CancellationToken cancellationToken);
}
