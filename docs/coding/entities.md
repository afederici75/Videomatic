# Entities

A child entity has an identity but lives inside one [aggregate](aggregates.md).

Use one only when the child means nothing without its parent, is always loaded with it and stays few. Otherwise make it an aggregate of its own, referred to by [typed ID](typed-ids.md).

```csharp
public sealed class OrderLine : Entity<OrderLineId>
{
    public ProductId ProductId { get; private set; }

    public int Quantity { get; private set; }

    internal static OrderLine Create(ProductId productId, int quantity)
    {
        if (quantity <= 0)
        {
            throw new DomainException("A line needs a quantity.");
        }

        return new OrderLine { ProductId = productId, Quantity = quantity };
    }

    // Required by Entity Framework.
    private OrderLine()
    {
    }
}
```

The aggregate holds the lines and is the one that changes them:

```csharp
private readonly List<OrderLine> _lines = [];

public IReadOnlyList<OrderLine> Lines => _lines.AsReadOnly();

public void LineAdded(ProductId productId, int quantity)
{
    ChangeStatus(OrderStatus.Pending, [OrderStatus.Pending]);
    _lines.Add(OrderLine.Create(productId, quantity));
    RegisterDomainEvent(new OrderLineAddedEvent(Id, productId, quantity));
}
```

## Rules

- Inherits `Entity<TId>`, and does not implement `IAggregateRoot`.
- One constructor, private, that takes nothing, placed and commented as in [aggregates](aggregates.md).
- `Create` and every method that changes it are `internal`, and only its aggregate calls them.
- Setters are private.
- Has no validator. It checks its own arguments.
- Raises no events: the aggregate does.
- Has no repository. It is saved and loaded with its aggregate.
