using Videomatic.SharedKernel.Events;

namespace Videomatic.SharedKernel;

/// <summary>The identity, the audit trail and the raised events every entity has.</summary>
public abstract class Entity<TId> : ITrackedEntity, IHasDomainEvents
    where TId : struct, IEquatable<TId>
{
    // Each is made when it is read, so that one raised before the first save can hold the ID it gave.
    private readonly List<Func<IDomainEvent>> _domainEvents = [];

    public TId Id { get; private set; }

    public string CreatedBy { get; private set; } = string.Empty;

    public DateTime CreatedOn { get; private set; }

    public string? UpdatedBy { get; private set; }

    public DateTime? UpdatedOn { get; private set; }

    // Explicit, so that an aggregate shows only what it does.
    IReadOnlyList<IDomainEvent> IHasDomainEvents.DomainEvents =>
        _domainEvents.Select(make => make()).ToList().AsReadOnly();

    void IHasDomainEvents.ClearDomainEvents() => _domainEvents.Clear();

    public void TrackCreation(string by, TimeProvider timeProvider)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(by);
        CreatedBy = by;
        CreatedOn = timeProvider.GetUtcNow().UtcDateTime;
    }

    public void TrackUpdate(string by, TimeProvider timeProvider)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(by);
        UpdatedBy = by;
        UpdatedOn = timeProvider.GetUtcNow().UtcDateTime;
    }

    protected void RegisterDomainEvent(IDomainEvent domainEvent) => _domainEvents.Add(() => domainEvent);

    /// <summary>
    /// For an event that needs what only the save gives, such as a new entity's ID. It is made afterwards,
    /// so it reads every value as it is then.
    /// </summary>
    protected void RegisterDomainEvent(Func<IDomainEvent> make) => _domainEvents.Add(make);
}
