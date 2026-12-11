# Specifications

> **Draft.** Still being reworked. Follow it until a better version replaces it.

A specification holds one query, so that handlers hold none.

```csharp
/// <summary>A customer's Orders, oldest first.</summary>
internal sealed class OrdersByCustomerSpecification : Specification<Order>
{
    public OrdersByCustomerSpecification(CustomerId customerId) =>
        Query.Where(order => order.CustomerId == customerId).OrderBy(order => order.Id);
}
```

At most one result:

```csharp
internal sealed class OrderByNumberSpecification : SingleResultSpecification<Order>
{
    public OrderByNumberSpecification(OrderNumber number) => Query.Where(order => order.Number == number);
}
```

## Rules

- Every query a handler makes goes through one. No query code in handlers.
- Loading by ID is the exception: use `GetByIdAsync`, with no specification.
- `internal sealed`, in `Application/<aggregate>/Specifications/`.
- Named for what it finds: `OrdersByCustomerSpecification`, or `OrderByNumberSpecification` for one. At most one result inherits `SingleResultSpecification<T>`.
- Takes its criteria, and any page and size, as constructor parameters. No settable properties.
- Builds the query only: no database calls and no changes.
- Says nothing about tracking. The [repository](persistence.md) decides.
- Tested against a real database.
