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

    /// <summary>Waits until the spans that have ended are as asked.</summary>
    public async Task WaitForAsync(Func<IReadOnlyCollection<Activity>, bool> condition)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        limit.CancelAfter(TimeSpan.FromSeconds(5));
        while (!condition(Spans))
        {
            await Task.Delay(TimeSpan.FromMilliseconds(20), limit.Token);
        }
    }

    public override void OnEnd(Activity data)
    {
        if (data.Recorded)
        {
            _spans.Enqueue(data);
        }
    }
}
