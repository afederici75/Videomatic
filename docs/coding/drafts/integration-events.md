# Integration events

> **Draft.** Still being reworked. Follow it until a better version replaces it.

An integration event tells another system or bounded context what happened. Inside one app, use [domain events](../domain-events.md).

```csharp
/// <summary>Sent: an Order was confirmed, for whoever ships or bills it.</summary>
public sealed record OrderConfirmedIntegrationEvent(int OrderId, int CustomerId, DateTimeOffset OccurredAt)
    : IIntegrationEvent;

/// <summary>Received: the system that manages customers disabled one.</summary>
public sealed record CustomerDisabledIntegrationEvent(int CustomerId, DateTimeOffset OccurredAt)
    : IIntegrationEvent;
```

## Rules

- A public sealed record that implements `IIntegrationEvent`.
- Named in the past tense, ending in `IntegrationEvent`.
- In `Application/<aggregate>/IntegrationEvents/`.
- Plain values only: no value objects, no typed IDs, no aggregates.
- Says when it happened.
- It is a public contract. Add only optional properties with a default. A change that would break a reader is a new event.

## Publishing

An integration event we send is always triggered by a [domain event](../domain-events.md). Its [handler](../domain-event-handlers.md) publishes it, and nothing else does.

```csharp
internal sealed class PublishOrderConfirmedHandler(IIntegrationEventsPublisher publisher)
    : IDomainEventHandler<OrderConfirmedEvent>
{
    private readonly IIntegrationEventsPublisher _publisher = publisher ?? throw new ArgumentNullException(nameof(publisher));

    public async Task Handle(OrderConfirmedEvent domainEvent, CancellationToken cancellationToken)
    {
        var integrationEvent = new OrderConfirmedIntegrationEvent(
            domainEvent.OrderId.Value, domainEvent.CustomerId.Value, domainEvent.ConfirmedOn);
        await _publisher.PublishIntegrationEventsAsync([integrationEvent], cancellationToken);
    }
}
```

- `IIntegrationEventsPublisher` writes the event to the message bus. Handlers do not use the broker's own library.
- The domain event is already saved, so a publish that fails is tried again by running the handler again. A reader may get an event twice.
