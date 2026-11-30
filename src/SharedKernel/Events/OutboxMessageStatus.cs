namespace Videomatic.SharedKernel.Events;

/// <summary>How far publishing a saved event has come.</summary>
public enum OutboxMessageStatus
{
    /// <summary>Not tried yet.</summary>
    Waiting = 0,

    /// <summary>Published: every handler has done its work.</summary>
    Succeeded = 1,

    /// <summary>The last attempt failed, and another is to come.</summary>
    Failed = 2,

    /// <summary>Given up. It stays, with its error, and is not tried again.</summary>
    Dead = 3,
}
