# Domain events

A domain event says what an aggregate did, for the rest of the app to react to.

```csharp
public sealed record OrderCancelledEvent(OrderId OrderId, string Reason) : IDomainEvent;
```

## Rules

- A sealed record that implements `IDomainEvent`, in the aggregate's `Events/` folder.
- Named in the past tense for what happened, ending in `Event`. No catch-all such as `OrderUpdatedEvent`.
- Carries IDs, plus only what a handler needs as it was at that moment.
- Never carries an aggregate, an entity or a connection.
- Has no methods, apart from rehydration.
- Raised only by its [aggregate](aggregates.md), with `RegisterDomainEvent`. A handler never publishes one.
- Raised on creation and on every change.
- Every event has a [handler](domain-event-handlers.md).
- The aggregate and its events are saved in one transaction.

## Rehydration

An event raised before its aggregate's first save cannot know the ID yet. It is rehydratable: after the insert it takes the ID, and any other value the database set.

```csharp
public sealed record OrderCreatedEvent(OrderId OrderId, CustomerId CustomerId)
    : IDomainEvent, IRehydratableDomainEvent<Order>
{
    public IDomainEvent RehydrateFromEntity(Order order) => this with { OrderId = order.Id };
}
```
