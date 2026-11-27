using System.Diagnostics;

namespace Videomatic.Application;

/// <summary>The name the app's spans are published under.</summary>
public static class ApplicationTelemetry
{
    public const string Name = "Videomatic";

    public static ActivitySource Traces { get; } = new(Name);
}
