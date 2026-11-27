using Videomatic.SharedKernel.Events;

namespace Videomatic.SharedKernel;

/// <summary>The identity, the audit trail and the raised events every entity has.</summary>
public abstract class Entity<TId> : ITrackedEntity, IRaisesEvents
    where TId : struct, IEquatable<TId>
{
    private readonly List<IDomainEvent> _events = [];

    public TId Id { get; private set; }

    public string CreatedBy { get; private set; } = string.Empty;

    public DateTime CreatedOn { get; private set; }

    public string? UpdatedBy { get; private set; }

    public DateTime? UpdatedOn { get; private set; }

    public bool HasEvents => _events.Count > 0;

    public IReadOnlyList<IDomainEvent> TakeEvents()
    {
        IReadOnlyList<IDomainEvent> taken = [.. _events];
        _events.Clear();
        return taken;
    }

    protected void Raise(IDomainEvent domainEvent) => _events.Add(domainEvent);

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
}
