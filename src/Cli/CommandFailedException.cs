namespace Videomatic.Cli;

/// <summary>An expected failure, whose message is all the person needs to see.</summary>
public sealed class CommandFailedException(string message, bool isUnreachable = false) : Exception(message)
{
    /// <summary>Whether the app could not be reached, so that asking again later may work.</summary>
    public bool IsUnreachable { get; } = isUnreachable;
}
