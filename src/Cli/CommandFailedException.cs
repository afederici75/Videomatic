namespace Videomatic.Cli;

/// <summary>An expected failure, whose message is all the person needs to see.</summary>
public class CommandFailedException(string message) : Exception(message);
