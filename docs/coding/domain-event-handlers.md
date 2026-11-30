# Domain event handlers

A handler reacts to one [domain event](domain-events.md).

```csharp
internal sealed class ReserveStockHandler(
    IRepository<Reservation> reservations, ILogger<ReserveStockHandler> logger)
    : IDomainEventHandler<OrderConfirmedEvent>
{
    private readonly IRepository<Reservation> _reservations = reservations ?? throw new ArgumentNullException(nameof(reservations));

    private readonly ILogger<ReserveStockHandler> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public async Task Handle(OrderConfirmedEvent domainEvent, CancellationToken cancellationToken)
    {
        var specification = new ReservationByOrderSpecification(domainEvent.OrderId);
        if (await _reservations.AnyAsync(specification, cancellationToken))
        {
            _logger.LogAlreadyReserved(domainEvent.OrderId);
            return;
        }

        await _reservations.AddAsync(Reservation.Create(domainEvent.OrderId), cancellationToken);
    }
}
```

## Shape

- An `internal sealed` class that implements `IDomainEventHandler<TEvent>`.
- Named for what it does, ending in `Handler`, so that two handlers of one event can differ.
- In `Application/<aggregate>/EventHandlers/`, under the aggregate that raised the event.
- Does one thing.

## What it may do

- Works through aggregates, repositories and services.
- Never sends a command. A service it calls must not just forward to a command in the same app.
- Never raises or publishes a domain event itself.
- Runs after the command's changes are saved, in a transaction of its own, so it cannot keep two aggregates in step at once. For that, see [commands](commands.md).

## Safe to run twice

1. Assume any event can arrive twice.
2. Check the state before acting. If the work is done, log it and return normally.
3. Where two runs could both pass the check, a unique database key stops the second.
4. Work outside the database, such as on files or other services, must be safe to repeat.

## When the work cannot be done

A handler throws an `AppException`, our own exception in the `Application` project, in two cases:

- the work cannot be done yet,
- an aggregate it needs is not found.

The event is then published again, a few seconds later. After 3 failed attempts it is given up, so this is only for what passes quickly.

```csharp
var order = await _orders.GetByIdAsync(domainEvent.OrderId, cancellationToken)
    ?? throw new AppException($"Order {domainEvent.OrderId} was not found.");
```
