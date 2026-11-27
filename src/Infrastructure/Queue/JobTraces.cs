using System.Diagnostics;
using Videomatic.Application;

namespace Videomatic.Infrastructure.Queue;

/// <summary>The span around one attempt at a Job, part of the trace the Job was queued under.</summary>
internal static class JobTraces
{
    private const string NamePrefix = "Job ";
    private const string AttemptTag = "attempt";

    public static Activity? Start(string command, string? traceParent, JobId jobId, VideoId videoId, int attempt)
    {
        // Nothing the worker happens to be inside is the Job's parent.
        Activity.Current = null;
        ActivityContext.TryParse(traceParent, null, out var parent);
        var span = ApplicationTelemetry.Traces.StartActivity(NamePrefix + command, ActivityKind.Consumer, parent);
        span?.SetTag(nameof(JobId), jobId.Value);
        span?.SetTag(nameof(VideoId), videoId.Value);
        span?.SetTag(AttemptTag, attempt);
        return span;
    }
}
