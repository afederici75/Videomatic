namespace Videomatic.Infrastructure;

/// <summary>
/// How often the background work looks for something to do, and how long it waits. None of it is a
/// setting for the person: it is gathered here so that tests need not wait as long.
/// </summary>
public sealed class WorkerOptions
{
    /// <summary>How often an idle lane looks for a Job.</summary>
    public TimeSpan JobCheck { get; set; } = TimeSpan.FromSeconds(1);

    /// <summary>How often undelivered events are looked for, besides right after a save.</summary>
    public TimeSpan EventCheck { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>How often the Vault folder is looked for.</summary>
    public TimeSpan VaultCheck { get; set; } = TimeSpan.FromSeconds(3);

    /// <summary>How long a claim lasts unless renewed.</summary>
    public TimeSpan Lease { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>
    /// How long a Job waits after running into the Vault out of reach in the middle of an attempt. One
    /// that is plainly out of reach is not claimed at all, so this paces only what the look misses, which
    /// may cost a question to YouTube each time.
    /// </summary>
    public TimeSpan VaultWait { get; set; } = TimeSpan.FromMinutes(1);

    // The pause between videos, within which YouTube held up in a test of 200 downloads.
    public TimeSpan PauseAtLeast { get; set; } = TimeSpan.FromSeconds(5);

    public TimeSpan PauseAtMost { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>How long to wait before trying again to save how a Job went.</summary>
    public TimeSpan SaveRetry { get; set; } = TimeSpan.FromSeconds(3);

    /// <summary>How long a shutdown lets a finished Job go on trying to save.</summary>
    public TimeSpan SaveGrace { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>How long a delivered event is kept.</summary>
    public TimeSpan DeliveredEventLife { get; set; } = TimeSpan.FromDays(7);

    public TimeSpan CleanupInterval { get; set; } = TimeSpan.FromHours(1);
}
