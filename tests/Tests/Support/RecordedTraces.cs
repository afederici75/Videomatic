using System.Collections.Concurrent;
using System.Diagnostics;
using OpenTelemetry;

namespace Videomatic.Tests.Support;

/// <summary>Keeps the trace steps the app would send to the dashboard.</summary>
public sealed class RecordedTraces : BaseProcessor<Activity>
{
    private readonly ConcurrentQueue<Activity> _steps = new();

    public IReadOnlyCollection<Activity> Steps => _steps;

    public void Clear() => _steps.Clear();

    public override void OnEnd(Activity data)
    {
        if (data.Recorded)
        {
            _steps.Enqueue(data);
        }
    }
}
