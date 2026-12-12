namespace Videomatic.SharedKernel.Events;

/// <summary>
/// The saved events that wait to be published, taken one at a time by a reader. Several readers, in this
/// program or others, share it, and none takes an event another holds.
/// </summary>
public interface IDomainEventQueue
{
    /// <summary>
    /// The events that are due, oldest first, each held by the caller while it is handled. When none is due it
    /// waits, for a save that makes one due or for the time the earliest comes due, and it ends only when the
    /// token is cancelled. An event whose holder dies is handed out again once its hold has run out.
    /// </summary>
    IAsyncEnumerable<OutboxMessage> ReadAsync(CancellationToken cancellationToken);

    /// <summary>Saves how publishing an event went, in the unit of work around the call, if there is one.</summary>
    Task SaveAsync(OutboxMessage message, CancellationToken cancellationToken);
}
