namespace Videomatic.SharedKernel;

/// <summary>
/// Work saved to be done later, which keeps where it was saved so that doing it can carry on that trace.
/// </summary>
public interface ITraceable
{
    /// <summary>The span it was added in, as a W3C trace parent. Null if it was added outside any.</summary>
    string? TraceParent { get; }

    void TrackTrace(string? traceParent);
}
