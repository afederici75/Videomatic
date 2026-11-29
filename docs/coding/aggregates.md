# Aggregates

An aggregate is saved and loaded as one, and is the only way to change what is inside it. It is a state machine that protects itself.

```csharp
public sealed class Order : Entity<OrderId>, IAggregateRoot
{
    public CustomerId CustomerId { get; private set; }

    public ShippingAddress ShippingAddress { get; private set; } = null!;

    public OrderStatus Status { get; private set; }

    public DateTimeOffset? ShippedOn { get; private set; }

    /// <exception cref="DomainException">The customer or the address is missing.</exception>
    public static Order Create(CustomerId customerId, ShippingAddress shippingAddress)
    {
        if (customerId.Value <= 0)
        {
            throw new DomainException("An Order cannot be created without a customer, and the ID given is not one.");
        }

        if (shippingAddress is null)
        {
            throw new DomainException("An Order cannot be created without an address, and none was given.");
        }

        var order = new Order
        {
            CustomerId = customerId,
            ShippingAddress = shippingAddress,
            Status = OrderStatus.Pending,
        };
        order.RegisterDomainEvent(new OrderCreatedEvent(order));
        return order;
    }

    public void ShippingAddressChanged(ShippingAddress shippingAddress)
    {
        if (shippingAddress is null)
        {
            throw new DomainException("ShippingAddressChanged requires an address, and none was given.");
        }

        if (shippingAddress == ShippingAddress)
        {
            return;
        }

        ChangeStatus(OrderStatus.Pending);
        ShippingAddress = shippingAddress;
        RegisterDomainEvent(new OrderShippingAddressChangedEvent(Id));
    }

    public void Shipped(TimeProvider timeProvider)
    {
        ChangeStatus(OrderStatus.Shipped);
        ShippedOn = timeProvider.GetUtcNow();
        RegisterDomainEvent(new OrderShippedEvent(Id));
    }

    // Each status, and the statuses it can be entered from. Only ChangeStatus reads it.
    private static readonly IReadOnlyDictionary<OrderStatus, IReadOnlyList<OrderStatus>> AllowedFrom =
        new Dictionary<OrderStatus, IReadOnlyList<OrderStatus>>
        {
            [OrderStatus.Pending] = [OrderStatus.Pending],
            [OrderStatus.Shipped] = [OrderStatus.Confirmed],
        };

    private void ChangeStatus(OrderStatus target)
    {
        if (!AllowedFrom[target].Contains(Status))
        {
            throw new DomainException($"An Order cannot go from {Status} to {target}.");
        }

        Status = target;
    }

    // Required by Entity Framework.
    private Order()
    {
    }
}
```

## Shape

- Inherits `Entity<TId>` with a [typed ID](typed-ids.md), and implements `IAggregateRoot`.
- One constructor, private, that takes nothing. It goes at the end of the class, with a one-line comment that Entity Framework requires it.
- A static `Create` factory makes a new one.
- Setters are private. A collection is exposed as `IReadOnlyList<T>` over a private field.
- Refers to other aggregates by typed ID only.
- Prefer no child [entities](entities.md).
- Reaches no database and no service.

## Changing state

- A static read-only dictionary, declared just above the private guard that alone reads it, lists for each status the statuses it can be entered from.
- Methods are named in the past tense, after the event they raise: `Shipped`, not `Ship`.
- Each method, in this order:
  1. checks its arguments,
  2. does nothing, and raises nothing, if a value is already what it is being set to,
  3. checks through one private guard that the change is allowed, even when the status stays the same,
  4. sets the fields,
  5. raises its [domain event](domain-events.md) with `RegisterDomainEvent`, or through `Changed` in an aggregate with a [version](#versions).
- A change that is not allowed throws a `DomainException`. It never does nothing quietly.
- A method that changes no state checks the state it needs.
- `Create` and every change raise an event. An exception, such as a progress number, is agreed first.
- An aggregate has no validator. It checks its own input.
- A method that needs the time takes a `TimeProvider`, which is required, and reads it once.

## Versions

An aggregate that more than one may change at once counts its changes, so that [one saved meanwhile](persistence.md#versions) is not saved over:

```csharp
public int Version { get; private set; }

private void Changed(IDomainEvent domainEvent)
{
    Version++;
    RegisterDomainEvent(domainEvent);
}
```

- Every change after `Create` ends in `Changed`, in place of `RegisterDomainEvent`.
- A change that must never make another be refused, such as a progress number, is agreed first and leaves the version as it is.
