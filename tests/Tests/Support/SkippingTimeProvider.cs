namespace Videomatic.Tests.Support;

/// <summary>The real clock, which a test can move forward to pass a delay without waiting it out.</summary>
public sealed class SkippingTimeProvider : TimeProvider
{
    private long _skipped;

    public override DateTimeOffset GetUtcNow() =>
        System.GetUtcNow() + TimeSpan.FromTicks(Interlocked.Read(ref _skipped));

    public void Skip(TimeSpan time) => Interlocked.Add(ref _skipped, time.Ticks);
}
