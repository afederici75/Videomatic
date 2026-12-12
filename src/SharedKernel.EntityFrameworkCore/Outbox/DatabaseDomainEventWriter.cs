using Microsoft.Extensions.DependencyInjection;

namespace Videomatic.SharedKernel.EntityFrameworkCore.Outbox;

/// <summary>Writes events as rows of the context's outbox.</summary>
internal sealed class DatabaseDomainEventWriter<TDbContext>(IServiceProvider services, TimeProvider timeProvider)
    : IDomainEventWriter
    where TDbContext : OutboxDbContext
{
    private readonly IServiceProvider _services = services ?? throw new ArgumentNullException(nameof(services));
    private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

    public async Task WriteAsync(IEnumerable<IDomainEvent> events, CancellationToken cancellationToken)
    {
        // Not a constructor parameter: the context needs its interceptors, one of them needs this writer,
        // and so asking for the context there hangs the app at startup.
        var database = _services.GetRequiredService<TDbContext>();
        var now = _timeProvider.GetUtcNow();
        database.AddRange(events.Select(raised => OutboxMessage.Create(raised, now)));
        await database.SaveChangesAsync(cancellationToken);
        // Told in the transaction, so that readers hear of it only once it is committed, and never if it is
        // undone. A reader that was not listening finds the rows anyway.
        await database.Database.ExecuteSqlRawAsync(
            $"SELECT pg_notify('{DatabaseDomainEventQueue<TDbContext>.Channel}', '')", cancellationToken);
    }
}
