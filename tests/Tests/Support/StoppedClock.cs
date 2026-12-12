namespace Videomatic.Tests.Support;

/// <summary>A clock that moves only when a test moves it, and so do its timers.</summary>
public sealed class StoppedClock : TimeProvider
{
    private readonly Lock _timing = new();
    private readonly List<StoppedTimer> _timers = [];
    private DateTimeOffset _now;

    public StoppedClock()
        : this(new DateTimeOffset(2026, 11, 29, 12, 0, 0, TimeSpan.Zero))
    {
    }

    /// <summary>A clock that starts at the time given, such as one near the real time that the Worker keeps.</summary>
    public StoppedClock(DateTimeOffset now) => _now = now;

    public DateTimeOffset Now => _now;

    public override DateTimeOffset GetUtcNow() => _now;

    // So that what is timed against it takes only as long as it is moved by.
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override long GetTimestamp() => _now.Ticks;

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new StoppedTimer(this, callback, state);
        timer.Change(dueTime, period);
        lock (_timing)
        {
            _timers.Add(timer);
        }

        return timer;
    }

    /// <summary>Moves the clock, and rings each timer that is then due, once.</summary>
    public void Advance(TimeSpan by)
    {
        _now += by;
        StoppedTimer[] timers;
        lock (_timing)
        {
            timers = [.. _timers];
        }

        foreach (var timer in timers)
        {
            timer.RingIfDue();
        }
    }
}
