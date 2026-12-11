# Integration event handlers

> **Draft.** Still being reworked. Follow it until a better version replaces it.

A handler reacts to an [integration event](../integration-events.md) from another system or bounded context.

```csharp
internal sealed class CancelPendingOrdersHandler(IRepository<Order> orders)
    : IIntegrationEventHandler<CustomerDisabledIntegrationEvent>
{
    private readonly IRepository<Order> _orders = orders ?? throw new ArgumentNullException(nameof(orders));

    public async Task Handle(CustomerDisabledIntegrationEvent integrationEvent, CancellationToken cancellationToken)
    {
        var customerId = new CustomerId(integrationEvent.CustomerId);
        var specification = new PendingOrdersByCustomerSpecification(customerId);
        foreach (var order in await _orders.ListAsync(specification, cancellationToken))
        {
            order.Cancelled(Reason);
            await _orders.UpdateAsync(order, cancellationToken);
        }
    }

    private const string Reason = "The customer was disabled.";
}
```

A repeat finds no pending Order, so it does nothing.

## Rules

- The rules for [domain event handlers](../domain-event-handlers.md) hold here too: shape, never sending a command, safe to run twice, and what to do when the work cannot be done.
- Implements `IIntegrationEventHandler<TEvent>`.
- Goes in the folder of the aggregate it changes: this one is in `Application/Orders/EventHandlers/`.
- Uses only the plain values in the event, never the sender's domain types.
- A message may arrive more than once. A repeat returns normally: throwing would only bring it back.
