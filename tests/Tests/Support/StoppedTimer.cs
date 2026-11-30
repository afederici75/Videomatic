namespace Videomatic.Tests.Support;

/// <summary>A timer of a <see cref="StoppedClock"/>, which rings only when the clock is moved.</summary>
internal sealed class StoppedTimer(StoppedClock clock, TimerCallback callback, object? state) : ITimer
{
    private readonly StoppedClock _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    private readonly TimerCallback _callback = callback ?? throw new ArgumentNullException(nameof(callback));
    private readonly object? _state = state;
    private DateTimeOffset? _due;
    private TimeSpan _period;

    public bool Change(TimeSpan dueTime, TimeSpan period)
    {
        _due = dueTime == Timeout.InfiniteTimeSpan ? null : _clock.Now + dueTime;
        _period = period;
        return true;
    }

    public void RingIfDue()
    {
        if (_due is not { } due || due > _clock.Now)
        {
            return;
        }

        _due = _period > TimeSpan.Zero ? _clock.Now + _period : null;
        _callback(_state);
    }

    public void Dispose() => _due = null;

    public ValueTask DisposeAsync()
    {
        Dispose();
        return ValueTask.CompletedTask;
    }
}
