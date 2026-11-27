namespace Videomatic.SharedKernel.Events;

internal sealed class EventPublisher(IPublisher publisher) : IEventPublisher
{
    private readonly IPublisher _publisher = publisher ?? throw new ArgumentNullException(nameof(publisher));

    // As an object, so that the handlers of the event's own type are the ones found.
    public Task Publish(IDomainEvent domainEvent, CancellationToken cancellationToken) =>
        _publisher.Publish((object)domainEvent, cancellationToken);
}
