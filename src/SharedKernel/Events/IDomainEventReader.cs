namespace Videomatic.SharedKernel.Events;

/// <summary>Reads the saved events that wait to be published, and saves how publishing each went.</summary>
public interface IDomainEventReader
{
    /// <summary>
    /// The waiting events, oldest first, from one query that hands them over one at a time, however many
    /// there are.
    /// </summary>
    IAsyncEnumerable<OutboxMessage> ReadEventsAsync(bool includeFailed, CancellationToken cancellationToken);

    /// <summary>Saves how publishing an event went, in the unit of work around the call, if there is one.</summary>
    Task SaveAsync(OutboxMessage message, CancellationToken cancellationToken);
}
