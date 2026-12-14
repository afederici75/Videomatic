namespace Videomatic.Cli;

/// <summary>Why the app refused a request.</summary>
public sealed record Problem(string? Detail = null);
