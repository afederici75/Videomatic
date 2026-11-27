namespace Videomatic.Cli;

/// <summary>What the command line reads of a Video the app sends.</summary>
public sealed record Video(string ProviderVideoId, string State);
