namespace Videomatic.SharedKernel.Telemetry;

/// <summary>
/// Names the IDs that may be recorded about an operation's result. Nothing else is read from it,
/// so a Transcript or a secret cannot reach a log.
/// </summary>
public interface ITelemetryIds
{
    IEnumerable<KeyValuePair<string, object>> TelemetryIds { get; }
}
