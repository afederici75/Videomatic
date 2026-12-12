namespace Videomatic.SharedKernel.Events;

/// <summary>
/// Looks after the lease of the work an event's handler is doing, while it does it. A lane asks it at
/// intervals, so that work that takes long is not taken for dead, and that work which is no longer wanted is
/// stopped. It also says when the work is next to be tried, and hands it back when the app shuts down.
/// </summary>
public interface IHandlingLease
{
    /// <summary>Renews the lease of the work the event is about.</summary>
    /// <returns>False if the work is no longer wanted, so that the handler is to be cancelled. True for
    /// an event it knows nothing about.</returns>
    Task<bool> RenewAsync(IDomainEvent domainEvent, CancellationToken cancellationToken);

    /// <summary>
    /// When the work is to be tried again, once the handler has returned: after a failed attempt, or while
    /// another holder's lease runs. The lane then hands the same event out again at that time.
    /// </summary>
    /// <returns>Null if the work is done, or is not to be tried again, or the event is not one it knows.</returns>
    Task<DateTimeOffset?> NextStartAsync(IDomainEvent domainEvent, CancellationToken cancellationToken);

    /// <summary>Hands back the work an attempt had begun, unused, as the app shuts down. Does nothing if none had.</summary>
    Task ReleaseAsync(IDomainEvent domainEvent, CancellationToken cancellationToken);
}
