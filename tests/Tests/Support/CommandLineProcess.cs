using System.Diagnostics;
using System.Reflection;

namespace Videomatic.Tests.Support;

/// <summary>The real <c>videomatic</c> program, run as a person would, with a home for its files of its own.</summary>
public sealed class CommandLineProcess : IDisposable
{
    private const string PathKey = "CommandLinePath";

    private static readonly string Program = typeof(CommandLineProcess).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .Single(attribute => attribute.Key == PathKey)
        .Value!;

    private readonly TemporaryFolder _config = new();

    public string SignInFile => Path.Combine(_config.Path, "videomatic", "cli.json");

    /// <param name="arguments">What follows <c>videomatic</c>.</param>
    /// <param name="input">What the person types when asked.</param>
    public async Task<CommandLineRun> Run(string[] arguments, string input = "")
    {
        using var running = Start(arguments, input);
        return await running.Finish();
    }

    /// <summary>The same, left running so that the test can watch it or interrupt it.</summary>
    public RunningCommand Start(string[] arguments, string input = "")
    {
        var start = new ProcessStartInfo("dotnet")
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        start.ArgumentList.Add(Program);
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        start.Environment["XDG_CONFIG_HOME"] = _config.Path;
        var process = Process.Start(start)!;
        process.StandardInput.WriteLine(input);
        process.StandardInput.Close();
        return new RunningCommand(process);
    }

    public void Dispose() => _config.Dispose();
}
