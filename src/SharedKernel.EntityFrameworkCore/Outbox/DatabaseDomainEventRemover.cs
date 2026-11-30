namespace Videomatic.SharedKernel.EntityFrameworkCore.Outbox;

/// <summary>Removes rows of the context's outbox.</summary>
internal sealed class DatabaseDomainEventRemover<TDbContext>(TDbContext database) : IDomainEventRemover
    where TDbContext : OutboxDbContext
{
    private readonly TDbContext _database = database ?? throw new ArgumentNullException(nameof(database));

    // One statement, however many rows, none of which is loaded.
    public Task<int> RemoveAsync(DateTimeOffset publishedBefore, CancellationToken cancellationToken) =>
        _database.Set<OutboxMessage>()
            .Where(message => message.Status == OutboxMessageStatus.Succeeded
                && message.ProcessedTimestamp < publishedBefore)
            .ExecuteDeleteAsync(cancellationToken);
}
