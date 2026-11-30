using System.Runtime.CompilerServices;

namespace Videomatic.SharedKernel.EntityFrameworkCore.Outbox;

/// <summary>Reads events from the rows of the context's outbox.</summary>
internal sealed class DatabaseDomainEventReader<TDbContext>(TDbContext database) : IDomainEventReader
    where TDbContext : OutboxDbContext
{
    private readonly TDbContext _database = database ?? throw new ArgumentNullException(nameof(database));

    public async IAsyncEnumerable<OutboxMessage> ReadEventsAsync(
        bool includeFailed, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        // Untracked, so that a row that has been handled is not kept in memory.
        var waiting = _database.Set<OutboxMessage>()
            .AsNoTracking()
            .Where(message => message.Status == OutboxMessageStatus.Waiting
                || (includeFailed && message.Status == OutboxMessageStatus.Failed))
            .OrderBy(message => message.Id)
            .AsAsyncEnumerable();
        await foreach (var message in waiting.WithCancellation(cancellationToken))
        {
            yield return message;
        }
    }

    public async Task SaveAsync(OutboxMessage message, CancellationToken cancellationToken)
    {
        _database.Update(message);
        await _database.SaveChangesAsync(cancellationToken);
    }
}
