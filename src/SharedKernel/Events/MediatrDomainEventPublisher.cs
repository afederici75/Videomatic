namespace Videomatic.SharedKernel.Events;

internal sealed class MediatrDomainEventPublisher(IPublisher publisher) : IDomainEventPublisher
{
    private readonly IPublisher _publisher = publisher ?? throw new ArgumentNullException(nameof(publisher));

    public Task PublishAsync(IDomainEvent domainEvent, CancellationToken cancellationToken) =>
        _publisher.Publish(domainEvent, cancellationToken);
}
