namespace Videomatic.SharedKernel.Events;

/// <summary>Something that holds the events it raised until they are saved with it.</summary>
public interface IRaisesEvents
{
    bool HasEvents { get; }

    /// <summary>The events raised since the last time, which are then no longer held.</summary>
    IReadOnlyList<IDomainEvent> TakeEvents();
}
