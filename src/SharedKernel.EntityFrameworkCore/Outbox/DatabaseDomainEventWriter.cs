using System.Transactions;
using Microsoft.Extensions.DependencyInjection;

namespace Videomatic.SharedKernel.EntityFrameworkCore.Outbox;

/// <summary>Writes events as rows of the context's outbox.</summary>
internal sealed class DatabaseDomainEventWriter<TDbContext>(IServiceProvider services, DomainEventSignal signal)
    : IDomainEventWriter
    where TDbContext : OutboxDbContext
{
    private readonly IServiceProvider _services = services ?? throw new ArgumentNullException(nameof(services));
    private readonly DomainEventSignal _signal = signal ?? throw new ArgumentNullException(nameof(signal));

    public async Task WriteAsync(IEnumerable<IDomainEvent> events, CancellationToken cancellationToken)
    {
        // Not a constructor parameter: the context needs its interceptors, one of them needs this writer,
        // and so asking for the context there hangs the app at startup.
        var database = _services.GetRequiredService<TDbContext>();
        database.AddRange(events.Select(OutboxMessage.Create));
        await database.SaveChangesAsync(cancellationToken);
        RaiseOnceCommitted();
    }

    // The publisher can read the events only once their transaction, which may be a command's, has ended.
    // One that was undone leaves nothing to read, so waking the publisher for it does no harm.
    private void RaiseOnceCommitted()
    {
        if (Transaction.Current is { } transaction)
        {
            transaction.TransactionCompleted += (_, _) => _signal.Raise();
        }
        else
        {
            _signal.Raise();
        }
    }
}
