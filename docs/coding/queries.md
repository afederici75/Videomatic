# Queries

A query reads something without changing it.

## One thing

```csharp
public sealed record GetOrderQuery(OrderId OrderId) : IQuery<Result<OrderResponse>>
{
    internal sealed class Handler(IReadRepository<Order> orders)
        : IQueryHandler<GetOrderQuery, Result<OrderResponse>>
    {
        private readonly IReadRepository<Order> _orders = orders ?? throw new ArgumentNullException(nameof(orders));

        public async Task<Result<OrderResponse>> Handle(GetOrderQuery query, CancellationToken cancellationToken)
        {
            var order = await _orders.GetByIdAsync(query.OrderId, cancellationToken);
            return order is null ? Result.NotFound() : Result.Success(OrderResponse.From(order));
        }
    }
}
```

## A list

A list is streamed: items are read as they are consumed, not gathered first.

```csharp
public sealed record ListOrdersQuery(CustomerId CustomerId) : IQuery<IAsyncEnumerable<OrderListItem>>
{
    internal sealed class Handler(IReadRepository<Order> orders)
        : IQueryHandler<ListOrdersQuery, IAsyncEnumerable<OrderListItem>>
    {
        private readonly IReadRepository<Order> _orders = orders ?? throw new ArgumentNullException(nameof(orders));

        public Task<IAsyncEnumerable<OrderListItem>> Handle(
            ListOrdersQuery query, CancellationToken cancellationToken) =>
            Task.FromResult(ReadAsync(new OrdersByCustomerSpecification(query.CustomerId), cancellationToken));

        private async IAsyncEnumerable<OrderListItem> ReadAsync(
            OrdersByCustomerSpecification specification,
            [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await foreach (var order in _orders.AsAsyncEnumerable(specification).WithCancellation(cancellationToken))
            {
                yield return OrderListItem.From(order);
            }
        }
    }
}
```

## Rules

- A sealed record ending in `Query`. Its inputs are constructor parameters.
- Returns `Result<T>`. A list returns `IAsyncEnumerable`, empty when nothing matches.
- Nested `Handler` and `Validator` as in [commands](commands.md). The handler implements `IQueryHandler`.
- A refused list query cannot return a result, so the validation behavior throws. See [failures](general.md#failures).
- Uses `IReadRepository` only. It saves nothing and raises nothing.
- Loads by ID with `GetByIdAsync`, and everything else with a [specification](specifications.md).

## Response types

- Sealed records of their own, in `Queries/`. Never an aggregate.
- One thing ends in `Response`. A list's items are named for what each is, such as `OrderListItem`.
- They keep [typed IDs](typed-ids.md).
