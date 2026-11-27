using System.Diagnostics;
using System.Transactions;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;
using Videomatic.Infrastructure.Outbox;
using Videomatic.Infrastructure.Persistence.Configurations;

namespace Videomatic.Infrastructure.Persistence.Interceptors;

/// <summary>
/// Writes the events that aggregates raised to the outbox, in the same transaction as the aggregates.
/// Those of one being inserted wait for the insert, which is when it gets its ID. It also keeps on each
/// Job the trace it was queued under, so that its work is part of that trace.
/// </summary>
internal sealed class OutboxInterceptor(OutboxSignal signal) : SaveChangesInterceptor
{
    private readonly OutboxSignal _signal = signal ?? throw new ArgumentNullException(nameof(signal));
    private List<IRaisesEvents> _inserting = [];
    private IDbContextTransaction? _transaction;

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData, InterceptionResult<int> result) =>
        throw new NotSupportedException("Save asynchronously, so that raised events are saved too.");

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        var context = eventData.Context!;
        foreach (var entry in context.ChangeTracker.Entries<IRaisesEvents>().Where(e => e.Entity.HasEvents).ToList())
        {
            if (entry.State == EntityState.Added)
            {
                _inserting.Add(entry.Entity);
            }
            else
            {
                Add(context, entry.Entity.TakeEvents());
            }
        }

        KeepTraces(context);
        if (_inserting.Count > 0 && Transaction.Current is null && context.Database.CurrentTransaction is null)
        {
            _transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        }

        return result;
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        var context = eventData.Context!;
        if (_inserting.Count > 0)
        {
            var inserted = _inserting;
            _inserting = [];
            foreach (var raiser in inserted)
            {
                Add(context, raiser.TakeEvents().Select(raised => raised is IRehydratableEvent early
                    ? early.Rehydrate((IAggregateRoot)raiser)
                    : raised));
            }

            // Comes back through here, with nothing left to insert.
            await context.SaveChangesAsync(cancellationToken);
            if (_transaction is { } own)
            {
                _transaction = null;
                await using (own)
                {
                    await own.CommitAsync(cancellationToken);
                }
            }
        }

        WakeDelivery();
        return result;
    }

    public override async Task SaveChangesFailedAsync(
        DbContextErrorEventData eventData, CancellationToken cancellationToken = default) => await Undo();

    public override async Task SaveChangesCanceledAsync(
        DbContextEventData eventData, CancellationToken cancellationToken = default) => await Undo();

    private static void Add(DbContext context, IEnumerable<IDomainEvent> events)
    {
        foreach (var raised in events)
        {
            context.Add(OutboxMessage.Create(raised, Activity.Current?.Id));
        }
    }

    // A Job queued, or started over, belongs to the trace that asked for it.
    private static void KeepTraces(DbContext context)
    {
        foreach (var entry in context.ChangeTracker.Entries<Job>())
        {
            var startedOver = entry.State == EntityState.Modified
                && entry.Entity.State == JobState.Waiting
                && entry.OriginalValues.GetValue<JobState>(nameof(Job.State)) is JobState.Succeeded or JobState.Failed;
            if (entry.State == EntityState.Added || startedOver)
            {
                entry.Property(JobConfiguration.TraceParent).CurrentValue = Activity.Current?.Id;
            }
        }
    }

    private async Task Undo()
    {
        _inserting = [];
        if (_transaction is { } own)
        {
            _transaction = null;
            // Disposing rolls back whatever was not committed.
            await own.DisposeAsync();
        }
    }

    private void WakeDelivery()
    {
        if (Transaction.Current is { } ambient)
        {
            // Nothing can be read until it commits.
            ambient.TransactionCompleted += (_, _) => _signal.Set();
        }
        else
        {
            _signal.Set();
        }
    }
}
