using Videomatic.Infrastructure;

namespace Videomatic.Tests.Support;

/// <summary>What a test gives the app it starts.</summary>
public sealed record RunningAppSettings
{
    public required string ConnectionString { get; init; }

    public required string ConfigPath { get; init; }

    public required string VaultPath { get; init; }

    public string VaultFolder { get; init; } = "Videomatic";

    public int Port { get; init; }

    public RecordedLogs Logs { get; init; } = new();

    public RecordedTraces Traces { get; init; } = new();

    public TimeProvider Time { get; init; } = new SkippingTimeProvider();

    /// <summary>What stands in for YouTube; without one the app asks the program at <see cref="YtDlpPath"/>.</summary>
    public FakeProvider? Provider { get; init; } = new();

    public string? YtDlpPath { get; init; }

    public WorkerOptions Workers { get; init; } = QuickWorkers();

    /// <summary>Looking often and not pausing between videos, so that tests need not wait.</summary>
    public static WorkerOptions QuickWorkers() => new()
    {
        JobCheck = TimeSpan.FromMilliseconds(50),
        EventCheck = TimeSpan.FromMilliseconds(100),
        VaultCheck = TimeSpan.FromMilliseconds(100),
        VaultWait = TimeSpan.FromMilliseconds(200),
        PauseAtLeast = TimeSpan.Zero,
        PauseAtMost = TimeSpan.Zero,
        SaveRetry = TimeSpan.FromMilliseconds(100),
    };
}
