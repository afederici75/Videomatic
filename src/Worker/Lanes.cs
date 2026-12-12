namespace Videomatic.Worker;

/// <summary>
/// The lanes the saved events are read in. Each event type is in exactly one, or its handlers would run twice.
/// </summary>
internal static class Lanes
{
    /// <summary>What goes to YouTube: the details, and later the download. One at a time, so that it is asked gently.</summary>
    public static EventLane Network { get; } = EventLane.Slow(
        nameof(Network), typeof(VideoCreatedEvent), typeof(VideoImportRestartedEvent), typeof(VideoDetailsFetchedEvent));

    /// <summary>
    /// Every other event, of milliseconds, such as a Job that gave up. A new event type is
    /// quick unless a slow lane names it.
    /// </summary>
    public static EventLane Quick { get; } = EventLane.Quick(nameof(Quick), Network);
}
