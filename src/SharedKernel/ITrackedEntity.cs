namespace Videomatic.SharedKernel;

/// <summary>Something whose rows say who made and changed them, and when.</summary>
public interface ITrackedEntity
{
    string CreatedBy { get; }

    DateTime CreatedOn { get; }

    string? UpdatedBy { get; }

    DateTime? UpdatedOn { get; }

    void TrackCreation(string by, TimeProvider timeProvider);

    void TrackUpdate(string by, TimeProvider timeProvider);
}
