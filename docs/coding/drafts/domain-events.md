# Domain events

> **Draft.** Still being reworked. Follow it until a better version replaces it.

A domain event says what an aggregate did, for the rest of the app to react to.

```csharp
public sealed record OrderCancelledEvent(OrderId OrderId, string Reason) : IDomainEvent;
```

## Rules

- A sealed record that implements `IDomainEvent`, in the aggregate's `Events/` folder.
- Named in the past tense for what happened, ending in `Event`. No catch-all such as `OrderUpdatedEvent`.
- Carries IDs, plus only what a handler needs as it was at that moment.
- Never carries an entity, an aggregate or a connection. An event is saved, and should hold nothing it does not need.
- Has no methods.
- Raised only by its [aggregate](../aggregates.md), with `RegisterDomainEvent`. A handler never publishes one.
- Raised on creation and on every change.
- Every event has a [handler](domain-event-handlers.md).
- The aggregate and its events are saved in one transaction.

## Creation and deletion

A new aggregate has no ID until its first save. So `Create` registers how to make the event that says so, ending in `CreatedEvent`, and it is made after the save:

```csharp
order.RegisterDomainEvent(() => new OrderCreatedEvent(order.Id));
```

- Only `Create` raises a `CreatedEvent`. A change that happens again later has an event of its own.
- Every other event is registered made. One made after the save would read every value as it is by then.

The event that says it was deleted, ending in `DeletedEvent`, also carries the values that say what was removed:

```csharp
public sealed record OrderDeletedEvent(OrderId OrderId, ShippingAddress ShippingAddress) : IDomainEvent;
```
