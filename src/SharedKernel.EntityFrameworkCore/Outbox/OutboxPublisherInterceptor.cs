using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Videomatic.SharedKernel.EntityFrameworkCore.Outbox;

/// <summary>
/// After a save, which is when a new entity has its ID, writes the events the saved entities raised. The
/// transaction that keeps the two together is the context's, an <see cref="OutboxDbContext"/>.
/// </summary>
/// <remarks>
/// Which entities raised events is noted before the save, as a removed entity is no longer tracked after it.
/// </remarks>
internal sealed class OutboxPublisherInterceptor(IDomainEventWriter writer) : SaveChangesInterceptor
{
    private readonly IDomainEventWriter _writer = writer ?? throw new ArgumentNullException(nameof(writer));

    private IReadOnlyList<IHasDomainEvents> _raisers = [];

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        _raisers = eventData.Context is { } context
            ? context.ChangeTracker.Entries<IHasDomainEvents>().Select(entry => entry.Entity).ToList()
            : [];
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    /// <exception cref="NotSupportedException">Always, as events are written only by an asynchronous save.</exception>
    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result) =>
        throw new NotSupportedException("Save asynchronously, so that raised events are written too.");

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        await _writer.WriteAsync(_raisers, cancellationToken);

        return await base.SavedChangesAsync(eventData, result, cancellationToken);
    }
}
