using Microsoft.Extensions.DependencyInjection;

namespace Videomatic.SharedKernel.EntityFrameworkCore.Outbox;

/// <summary>Writes events as rows of the context's outbox.</summary>
internal sealed class DatabaseDomainEventWriter<TDbContext>(IServiceProvider services) : IDomainEventWriter
    where TDbContext : OutboxDbContext
{
    private readonly IServiceProvider _services = services ?? throw new ArgumentNullException(nameof(services));

    public async Task WriteAsync(IEnumerable<IDomainEvent> events, CancellationToken cancellationToken)
    {
        // Not a constructor parameter: the context needs its interceptors, one of them needs this writer,
        // and so asking for the context there hangs the app at startup.
        var database = _services.GetRequiredService<TDbContext>();
        database.AddRange(events.Select(OutboxMessage.Create));
        await database.SaveChangesAsync(cancellationToken);
    }
}
