namespace Videomatic.SharedKernel.Events;

public static class DomainEventWriterExtensions
{
    /// <summary>Takes the events the entities raised, which they then forget, and has them written.</summary>
    public static Task WriteAsync(
        this IDomainEventWriter writer, IEnumerable<IHasDomainEvents> raisers, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(writer);
        ArgumentNullException.ThrowIfNull(raisers);
        var holders = raisers.ToList();
        var events = holders.SelectMany(holder => holder.DomainEvents).ToList();
        // Forgotten before they are written, as writing them may be a save that looks for events again.
        holders.ForEach(holder => holder.ClearDomainEvents());
        return events.Count > 0 ? writer.WriteAsync(events, cancellationToken) : Task.CompletedTask;
    }
}
