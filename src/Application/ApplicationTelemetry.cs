using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Videomatic.Application;

/// <summary>The name the app's spans and metrics are published under.</summary>
public static class ApplicationTelemetry
{
    public const string Name = "Videomatic";

    public static ActivitySource Traces { get; } = new(Name);

    public static Meter Metrics { get; } = new(Name);

    /// <summary>How long a Job was due before a worker took it.</summary>
    public static Histogram<double> JobWait { get; } = Metrics.CreateHistogram<double>("videomatic.job.wait", "s");
}
