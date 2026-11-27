namespace Videomatic.SharedKernel.Behaviors.Tracing;

/// <summary>Where the app publishes its spans.</summary>
public sealed record TracingBehaviorOptions(ActivitySource Source);
