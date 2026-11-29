# Domain events

A domain event says what an aggregate did, for the rest of the app to react to.

```csharp
public sealed record OrderCancelledEvent(OrderId OrderId, string Reason) : IDomainEvent;
```

## Rules

- A sealed record that implements `IDomainEvent`, in the aggregate's `Events/` folder.
- Named in the past tense for what happened, ending in `Event`. No catch-all such as `OrderUpdatedEvent`.
- Carries IDs, plus only what a handler needs as it was at that moment.
- Never carries an entity or a connection, and never an aggregate except on [creation and deletion](#creation-and-deletion).
- Has no methods.
- Raised only by its [aggregate](aggregates.md), with `RegisterDomainEvent`. A handler never publishes one.
- Raised on creation and on every change.
- Every event has a [handler](domain-event-handlers.md).
- The aggregate and its events are saved in one transaction.

## Creation and deletion

A new aggregate has no ID until its first save. So the event that says it was created, ending in `CreatedEvent`, carries the aggregate itself, and the ID is read from it after the insert.

The event that says it was deleted, ending in `DeletedEvent`, carries the aggregate too, so that a handler can read what was removed.

```csharp
public sealed record OrderCreatedEvent(Order Order) : IDomainEvent;

public sealed record OrderDeletedEvent(Order Order) : IDomainEvent;
```

- Only `Create` raises a `CreatedEvent`. A change that happens again later has an event of its own.
- Every other event carries the ID, never the aggregate.
