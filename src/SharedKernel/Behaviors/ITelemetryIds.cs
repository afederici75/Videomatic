namespace Videomatic.SharedKernel.Behaviors;

/// <summary>
/// Implemented by the values of results that identify what a request touched, so that logs
/// and spans can carry those IDs and nothing else.
/// </summary>
public interface ITelemetryIds
{
    IEnumerable<KeyValuePair<string, object>> TelemetryIds { get; }
}
