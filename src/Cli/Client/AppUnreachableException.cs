namespace Videomatic.Cli.Client;

/// <summary>The app gave no answer, which may pass, so what only watches can ask again.</summary>
public sealed class AppUnreachableException(string message) : CommandFailedException(message);
