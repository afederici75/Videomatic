namespace Videomatic.Cli;

public static class ExitCode
{
    public const int Success = 0;

    /// <summary>Anything that stopped the command from doing what was asked.</summary>
    public const int Error = 2;
}
