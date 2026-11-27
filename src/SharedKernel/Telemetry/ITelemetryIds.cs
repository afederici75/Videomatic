namespace Videomatic.SharedKernel.Telemetry;

/// <summary>
/// Names the IDs that may be recorded about a message or its result. Nothing else is read from either,
/// so a Transcript or a secret cannot reach a log.
/// </summary>
public interface ITelemetryIds
{
    IEnumerable<KeyValuePair<string, object>> TelemetryIds { get; }
}
