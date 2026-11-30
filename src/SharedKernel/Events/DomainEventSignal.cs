namespace Videomatic.SharedKernel.Events;

/// <summary>Wakes the publisher once new events can be read, so that none waits for its next check.</summary>
public sealed class DomainEventSignal : IDisposable
{
    private readonly SemaphoreSlim _raised = new(0, 1);
    private readonly Lock _raising = new();

    /// <summary>Raised any number of times before the next wait, it ends that one wait.</summary>
    public void Raise()
    {
        lock (_raising)
        {
            if (_raised.CurrentCount == 0)
            {
                _raised.Release();
            }
        }
    }

    /// <summary>Waits until raised, for no longer than given.</summary>
    internal Task WaitAsync(TimeSpan atMost, CancellationToken cancellationToken) =>
        _raised.WaitAsync(atMost, cancellationToken);

    public void Dispose() => _raised.Dispose();
}
