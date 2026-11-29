# Domain events

A domain event says what an aggregate did, for the rest of the app to react to.

```csharp
public sealed record OrderCancelledEvent(OrderId OrderId, string Reason) : IDomainEvent;
```

## Rules

- A sealed record that implements `IDomainEvent`, in the aggregate's `Events/` folder.
- Named in the past tense for what happened, ending in `Event`. No catch-all such as `OrderUpdatedEvent`.
- Carries IDs, plus only what a handler needs as it was at that moment.
- Never carries an entity or a connection, and never an aggregate except as [creation](#creation) says.
- Has no methods.
- Raised only by its [aggregate](aggregates.md), with `RegisterDomainEvent`. A handler never publishes one.
- Raised on creation and on every change.
- Every event has a [handler](domain-event-handlers.md).
- The aggregate and its events are saved in one transaction.

## Creation

A new aggregate has no ID until its first save. So the event that says it was created, ending in `CreatedEvent`, carries the aggregate itself, and the ID is read from it after the insert.

```csharp
public sealed record OrderCreatedEvent(Order Order) : IDomainEvent;
```

- Only `Create` raises it.
- Every other event carries the ID, never the aggregate. A change that happens again later has an event of its own.
