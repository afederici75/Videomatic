namespace Videomatic.SharedKernel.Events;

/// <summary>
/// Looks after the lease of the work an event's handler is doing, while it does it. A lane asks it at
/// intervals, so that work that takes long is not taken for dead, and that work which is no longer wanted is
/// stopped.
/// </summary>
public interface IHandlingLease
{
    /// <summary>Renews the lease of the work the event is about.</summary>
    /// <returns>False if the work is no longer wanted, so that the handler is to be cancelled. True for
    /// an event it knows nothing about.</returns>
    Task<bool> RenewAsync(IDomainEvent domainEvent, CancellationToken cancellationToken);
}
