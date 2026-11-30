namespace Videomatic.SharedKernel.Events;

/// <summary>Removes the saved events that have done their work.</summary>
public interface IDomainEventRemover
{
    /// <summary>
    /// Removes the events published before the given time, and returns how many. One that was never
    /// published stays, however old.
    /// </summary>
    Task<int> RemoveAsync(DateTimeOffset publishedBefore, CancellationToken cancellationToken);
}
