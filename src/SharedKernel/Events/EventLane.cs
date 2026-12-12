namespace Videomatic.SharedKernel.Events;

/// <summary>
/// The event types one reader takes from the saved events, at its own pace. Each event type belongs to exactly
/// one lane, or it would be handled twice, so a lane takes either the types it names or all the others.
/// </summary>
[DebuggerDisplay("{Name}")]
public sealed record EventLane
{
    private EventLane(string name, IReadOnlyCollection<string> eventTypes, bool takesOthers)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Name = name;
        EventTypes = eventTypes;
        TakesOthers = takesOthers;
    }

    public string Name { get; }

    /// <summary>The names of the event types the lane names, which it takes or leaves, as <see cref="TakesOthers"/> says.</summary>
    public IReadOnlyCollection<string> EventTypes { get; }

    /// <summary>The lane takes the event types that are not named, instead of those that are.</summary>
    public bool TakesOthers { get; }

    /// <summary>
    /// The handlers take long, so while one runs the lane keeps its lease and stops it once its work is no longer
    /// wanted, and each change a handler saves is kept at once. In a quick lane all of a handler's saves, and the
    /// mark that its event is published, are kept together or not at all.
    /// </summary>
    public bool IsSlow => !TakesOthers;

    /// <summary>A slow lane, which takes only the types named.</summary>
    public static EventLane Slow(string name, params IEnumerable<Type> eventTypes) =>
        new(name, [.. eventTypes.Select(type => type.Name)], takesOthers: false);

    /// <summary>A quick lane, which takes every type the given slow lanes do not, so that none is in two.</summary>
    /// <exception cref="ArgumentException">A lane given is itself a quick one.</exception>
    public static EventLane Quick(string name, params IEnumerable<EventLane> slowLanes)
    {
        var lanes = slowLanes.ToList();
        return lanes.Any(lane => !lane.IsSlow)
            ? throw new ArgumentException("Only slow lanes name their types.", nameof(slowLanes))
            : new(name, [.. lanes.SelectMany(lane => lane.EventTypes)], takesOthers: true);
    }
}
