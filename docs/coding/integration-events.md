# Integration events

An integration event tells another system or bounded context what happened. Inside one app, use [domain events](domain-events.md).

```csharp
/// <summary>An Order was confirmed, for whoever ships or bills it.</summary>
public sealed record OrderConfirmedIntegrationEvent(int OrderId, int CustomerId, DateTimeOffset OccurredAt)
    : IIntegrationEvent;
```

## Rules

- A public sealed record that implements `IIntegrationEvent`.
- Named in the past tense, ending in `IntegrationEvent`.
- In `Application/<aggregate>/IntegrationEvents/`.
- Plain values only: no value objects, no typed IDs, no aggregates.
- Says when it happened.
- It is a public contract. Add only optional properties with a default. A change that would break a reader is a new event.
- A [domain event handler](domain-event-handlers.md) publishes it:

```csharp
await _publisher.PublishIntegrationEventsAsync(
    [new OrderConfirmedIntegrationEvent(order.Id.Value, order.CustomerId.Value, _timeProvider.GetUtcNow())],
    cancellationToken);
```

- `IIntegrationEventsPublisher` writes to an outbox in the same transaction. Never call the message broker directly.
