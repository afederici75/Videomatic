# Integration event handlers

A handler reacts to an [integration event](integration-events.md) from another system or bounded context.

```csharp
internal sealed class OpenInvoiceHandler(IRepository<Invoice> invoices, ILogger<OpenInvoiceHandler> logger)
    : IIntegrationEventHandler<OrderConfirmedIntegrationEvent>
{
    private readonly IRepository<Invoice> _invoices = invoices ?? throw new ArgumentNullException(nameof(invoices));

    private readonly ILogger<OpenInvoiceHandler> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public async Task Handle(OrderConfirmedIntegrationEvent integrationEvent, CancellationToken cancellationToken)
    {
        var specification = new InvoiceByOrderSpecification(integrationEvent.OrderId);
        if (await _invoices.AnyAsync(specification, cancellationToken))
        {
            _logger.LogAlreadyInvoiced(integrationEvent.OrderId);
            return;
        }

        await _invoices.AddAsync(Invoice.Create(integrationEvent.OrderId), cancellationToken);
    }
}
```

## Rules

- The rules for [domain event handlers](domain-event-handlers.md) hold here too: shape, never sending a command, and safe to run twice.
- Implements `IIntegrationEventHandler<TEvent>`.
- Lives with the aggregate it changes.
- Uses only the plain values in the event, never the sender's domain types.
- A message may arrive more than once. A repeat returns normally: throwing would only bring it back.
