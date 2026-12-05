# Commands

A command is a request to change something, sent by the person to start a flow. The work done during a flow, such as a Job's, is not a command: it is a service in `Services/`, started by whatever runs the flow.

```csharp
public sealed record CreateOrderCommand(CustomerId CustomerId, string Street, string City)
    : ICommand<Result<CreateOrderResponse>>
{
    internal sealed class Validator : AbstractValidator<CreateOrderCommand>
    {
        public Validator(IReadRepository<Customer> customers)
        {
            ArgumentNullException.ThrowIfNull(customers);

            RuleFor(command => command.Street).NotEmpty();
            RuleFor(command => command.City).NotEmpty();
            RuleFor(command => command.CustomerId)
                .MustAsync(async (id, cancellationToken) => await customers.GetByIdAsync(id, cancellationToken) is not null)
                .WithMessage("There is no such customer.");
        }
    }

    internal sealed class Handler(IRepository<Order> orders)
        : ICommandHandler<CreateOrderCommand, Result<CreateOrderResponse>>
    {
        private readonly IRepository<Order> _orders = orders ?? throw new ArgumentNullException(nameof(orders));

        public async Task<Result<CreateOrderResponse>> Handle(
            CreateOrderCommand command, CancellationToken cancellationToken)
        {
            var order = Order.Create(command.CustomerId, new ShippingAddress(command.Street, command.City));
            await _orders.AddAsync(order, cancellationToken);
            return Result.Created(CreateOrderResponse.From(order));
        }
    }
}
```

## Shape

- A sealed record named for what to do, ending in `Command`. Its inputs are constructor parameters.
- Returns `Result` or `Result<T>`.
- A nested `internal sealed` `Handler`, which implements `ICommandHandler`.
- A nested `internal sealed` `Validator`, only if there are rules.

## Validator

- Checks the input, including that what it refers to exists. It calls no other service.
- May read through `IReadRepository`, with `MustAsync`. It changes nothing.
- Runs before the handler, so invalid input never reaches it. The handler does not repeat its checks.
- Runs before the command's transaction, so a database key still guards what can change in between.

## Handler

- Stays thin: rules belong in the [aggregate](aggregates.md).
- Reaches data through `IRepository` for what it changes and `IReadRepository` for what it only reads, with [specifications](specifications.md).
- Saves a new aggregate with `AddAsync` and a changed one with `UpdateAsync`. It never calls `SaveChangesAsync` or manages a transaction: a behavior gives each command one, kept only if the command succeeds.
- Returns expected failures, such as `Result.NotFound()`. See [failures](general.md#failures).
- Never sends a command, and never publishes a domain event.

## More than one aggregate

- A command changes one aggregate. Others follow from its [domain events](domain-events.md).
- When two or more must change together or not at all, a service does it, called by the handler:

  ```csharp
  await _stockTransferService.TransferAsync(sourceStock, targetStock, quantity, cancellationToken);
  ```

- The command's transaction covers what the service saves. The service starts and commits nothing.

## Response types

- A sealed record of its own, ending in `Response`, in `Commands/`. Never an aggregate.
- May carry more than the new ID.
- Keeps [typed IDs](typed-ids.md).

```csharp
public sealed record CreateOrderResponse(OrderId Id, string Status)
{
    public static CreateOrderResponse From(Order order) => new(order.Id, order.Status.ToString());
}
```
