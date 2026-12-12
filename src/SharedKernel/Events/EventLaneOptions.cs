namespace Videomatic.SharedKernel.Events;

/// <summary>How a slow lane looks after the handler that is at work.</summary>
public sealed record EventLaneOptions
{
    /// <summary>How often the lease of the event and of its work is renewed. Well inside the lease, so that one missed renewal does not lose it.</summary>
    public TimeSpan RenewalInterval { get; init; } = TimeSpan.FromSeconds(20);
}
