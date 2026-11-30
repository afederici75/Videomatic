namespace Videomatic.Tests.Support;

/// <summary>An event as the database holds it, with how publishing it went.</summary>
public sealed record SavedEvent(string Type, string Status, int AttemptCount, string? Error, bool Processed);
