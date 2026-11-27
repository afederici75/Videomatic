namespace Videomatic.SharedKernel.Events;

/// <summary>Hands an event to every handler of it.</summary>
public interface IEventPublisher
{
    Task Publish(IDomainEvent domainEvent, CancellationToken cancellationToken);
}
