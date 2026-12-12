namespace Videomatic.SharedKernel.Events;

/// <summary>
/// The saved events that wait to be published, taken one at a time by a reader. Several readers, in this
/// program or others, share it, and none takes an event another holds.
/// </summary>
public interface IDomainEventQueue
{
    /// <summary>
    /// The events of the lane that are due, oldest first, each held by the caller while it is handled. When none
    /// is due it waits, for a save that makes one due or for the time the earliest comes due, and it ends only
    /// when the token is cancelled. An event whose holder dies is handed out again once its hold has run out.
    /// </summary>
    IAsyncEnumerable<OutboxMessage> ReadAsync(EventLane lane, CancellationToken cancellationToken);

    /// <summary>Holds an event for longer, as its handler is still at work.</summary>
    Task RenewAsync(OutboxMessage message, CancellationToken cancellationToken);

    /// <summary>Saves how publishing an event went, in the unit of work around the call, if there is one.</summary>
    Task SaveAsync(OutboxMessage message, CancellationToken cancellationToken);
}
