using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Videomatic.SharedKernel.EntityFrameworkCore.Outbox;

/// <summary>
/// After a save, which is when a new entity has its ID, writes the events the saved entities raised. The
/// transaction that keeps the two together is the context's, an <see cref="OutboxDbContext"/>.
/// </summary>
internal sealed class OutboxPublisherInterceptor(IDomainEventWriter writer) : SaveChangesInterceptor
{
    private readonly IDomainEventWriter _writer = writer ?? throw new ArgumentNullException(nameof(writer));

    /// <exception cref="NotSupportedException">Always, as events are written only by an asynchronous save.</exception>
    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result) =>
        throw new NotSupportedException("Save asynchronously, so that raised events are written too.");

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is { } context)
        {
            var raisers = context.ChangeTracker.Entries<IHasDomainEvents>().Select(entry => entry.Entity);
            await _writer.WriteAsync(raisers, cancellationToken);
        }

        return await base.SavedChangesAsync(eventData, result, cancellationToken);
    }
}
