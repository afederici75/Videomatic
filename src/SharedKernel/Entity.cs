using Videomatic.SharedKernel.Events;

namespace Videomatic.SharedKernel;

/// <summary>The identity, the audit trail and the raised events every entity has.</summary>
public abstract class Entity<TId> : ITrackedEntity, IHasDomainEvents
    where TId : struct, IEquatable<TId>
{
    private readonly List<IDomainEvent> _domainEvents = [];

    public TId Id { get; private set; }

    public string CreatedBy { get; private set; } = string.Empty;

    public DateTime CreatedOn { get; private set; }

    public string? UpdatedBy { get; private set; }

    public DateTime? UpdatedOn { get; private set; }

    // Explicit, so that an aggregate shows only what it does.
    IReadOnlyList<IDomainEvent> IHasDomainEvents.DomainEvents => _domainEvents.AsReadOnly();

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

    protected void RegisterDomainEvent(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);
}
