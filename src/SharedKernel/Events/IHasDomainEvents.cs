namespace Videomatic.SharedKernel.Events;

/// <summary>Something that holds the events it has raised.</summary>
public interface IHasDomainEvents
{
    /// <summary>The events raised since it was made or loaded and not yet saved, oldest first.</summary>
    IReadOnlyList<IDomainEvent> DomainEvents { get; }

    /// <summary>Forgets the events, once they are saved.</summary>
    void ClearDomainEvents();
}
