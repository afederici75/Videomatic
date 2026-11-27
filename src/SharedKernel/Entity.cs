namespace Videomatic.SharedKernel;

/// <summary>The identity and the audit trail every entity has.</summary>
public abstract class Entity<TId> : ITrackedEntity
    where TId : struct, IEquatable<TId>
{
    public TId Id { get; private set; }

    public string CreatedBy { get; private set; } = string.Empty;

    public DateTime CreatedOn { get; private set; }

    public string? UpdatedBy { get; private set; }

    public DateTime? UpdatedOn { get; private set; }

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
