using System.Collections.Concurrent;
using System.Diagnostics;
using OpenTelemetry;

namespace Videomatic.Tests.Support;

/// <summary>Keeps the spans the app would send to the dashboard.</summary>
public sealed class RecordedTraces : BaseProcessor<Activity>
{
    private readonly ConcurrentQueue<Activity> _spans = new();

    public IReadOnlyCollection<Activity> Spans => _spans;

    public void Clear() => _spans.Clear();

    public override void OnEnd(Activity data)
    {
        if (data.Recorded)
        {
            _spans.Enqueue(data);
        }
    }
}
