using System.Runtime.CompilerServices;
using Npgsql;

namespace Videomatic.SharedKernel.EntityFrameworkCore.Outbox;

/// <summary>
/// Reads the rows of the context's outbox as a queue. A reader takes the oldest due row nobody holds, with
/// <c>FOR UPDATE SKIP LOCKED</c>, and holds it for a lease. When no row is due it waits for PostgreSQL's
/// <c>NOTIFY</c>, which is only a wake-up: the table is the record.
/// </summary>
internal sealed class DatabaseDomainEventQueue<TDbContext>(
    TDbContext database, NpgsqlDataSource dataSource, TimeProvider timeProvider) : IDomainEventQueue
    where TDbContext : OutboxDbContext
{
    /// <summary>What a save notifies, and a reader listens to.</summary>
    internal const string Channel = "outbox_saved";

    private readonly TDbContext _database = database ?? throw new ArgumentNullException(nameof(database));
    private readonly NpgsqlDataSource _dataSource = dataSource ?? throw new ArgumentNullException(nameof(dataSource));
    private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

    public async IAsyncEnumerable<OutboxMessage> ReadAsync(
        EventLane lane, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        // A connection of its own, as one that waits for a notification can do nothing else. Listening comes
        // before the first look, so that a save in between is heard.
        await using var listener = await _dataSource.OpenConnectionAsync(cancellationToken);
        await using (var listen = listener.CreateCommand())
        {
            listen.CommandText = $"LISTEN {Channel}";
            await listen.ExecuteNonQueryAsync(cancellationToken);
        }

        while (true)
        {
            var claimed = await ClaimAsync(lane, cancellationToken);
            if (claimed is not null)
            {
                yield return claimed;
                continue;
            }

            // A notification heard while handling an event is still there, so the wait ends at once.
            using var due = await DueTimerAsync(lane, cancellationToken);
            using var wake = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, due.Token);
            try
            {
                await listener.WaitAsync(wake.Token);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                // The earliest row came due.
            }
        }
    }

    public async Task RenewAsync(OutboxMessage message, CancellationToken cancellationToken)
    {
        var until = _timeProvider.GetUtcNow() + Lease;
        await _database.Set<OutboxMessage>()
            .Where(saved => saved.Id == message.Id)
            .ExecuteUpdateAsync(
                update => update.SetProperty(saved => saved.ClaimedUntil, until), cancellationToken);
    }

    public async Task SaveAsync(OutboxMessage message, CancellationToken cancellationToken)
    {
        _database.Update(message);
        await _database.SaveChangesAsync(cancellationToken);
    }

    // Picked, not measured: long enough for a handler of milliseconds, short enough that a dead reader's
    // event is soon read again.
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(1);

    private static readonly TimeSpan LongestWait = TimeSpan.FromDays(1);

    private static readonly string[] Unfinished =
        [nameof(OutboxMessageStatus.Waiting), nameof(OutboxMessageStatus.Failed)];

    private async Task<OutboxMessage?> ClaimAsync(EventLane lane, CancellationToken cancellationToken)
    {
        var now = _timeProvider.GetUtcNow();
        // Untracked, so that a row that has been handled is not kept in memory.
        var claimed = await _database.Set<OutboxMessage>()
            .FromSqlRaw(
                $$"""
                UPDATE "{{OutboxMessageConfiguration.TableName}}" SET "ClaimedUntil" = {0}
                WHERE "Id" = (
                    SELECT "Id" FROM "{{OutboxMessageConfiguration.TableName}}"
                    WHERE "Status" = ANY({1}) AND "DueOn" <= {2} AND ("ClaimedUntil" IS NULL OR "ClaimedUntil" <= {2})
                        AND ("Type" = ANY({3})) = {4}
                    ORDER BY "Id" FOR UPDATE SKIP LOCKED LIMIT 1)
                RETURNING *
                """,
                now + Lease, Unfinished, now, lane.EventTypes.ToArray(), !lane.TakesOthers)
            .AsNoTracking()
            .ToListAsync(cancellationToken);
        return claimed.SingleOrDefault();
    }

    // Rings when the earliest row that is not due now comes due or its hold runs out. Never, if none will.
    private async Task<CancellationTokenSource> DueTimerAsync(EventLane lane, CancellationToken cancellationToken)
    {
        var types = lane.EventTypes.ToArray();
        var next = await _database.Set<OutboxMessage>()
            .Where(message => message.Status == OutboxMessageStatus.Waiting
                || message.Status == OutboxMessageStatus.Failed)
            .Where(message => types.Contains(message.Type) == !lane.TakesOthers)
            .Select(message => (DateTimeOffset?)(message.ClaimedUntil > message.DueOn
                ? message.ClaimedUntil
                : message.DueOn))
            .OrderBy(readyAt => readyAt)
            .FirstOrDefaultAsync(cancellationToken);
        var wait = next is { } readyAt ? readyAt - _timeProvider.GetUtcNow() : Timeout.InfiniteTimeSpan;
        // A timer cannot be set for longer than about 49 days. The wait ends sooner and looks again.
        return new CancellationTokenSource(
            wait == Timeout.InfiniteTimeSpan ? wait : (wait < TimeSpan.Zero ? TimeSpan.Zero : wait > LongestWait ? LongestWait : wait), _timeProvider);
    }
}
