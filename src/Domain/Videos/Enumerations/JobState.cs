namespace Videomatic.Domain.Videos.Enumerations;

/// <summary>Where a Job stands.</summary>
public enum JobState
{
    /// <summary>No attempt is under way, and one may still come.</summary>
    Waiting = 0,

    /// <summary>An attempt is under way.</summary>
    Running = 1,

    /// <summary>The work is done.</summary>
    Succeeded = 2,

    /// <summary>The Job gave up.</summary>
    Failed = 3,

    /// <summary>The work is no longer wanted.</summary>
    Stopped = 4,
}
