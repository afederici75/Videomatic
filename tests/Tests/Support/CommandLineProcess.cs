using System.Diagnostics;
using System.Reflection;

namespace Videomatic.Tests.Support;

/// <summary>The real <c>videomatic</c> program, run as a person would, with a home for its files of its own.</summary>
public sealed class CommandLineProcess : IDisposable
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    private const string PathKey = "CommandLinePath";

    private static readonly string Program = typeof(CommandLineProcess).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .Single(attribute => attribute.Key == PathKey)
        .Value!;

    private readonly TemporaryFolder _config = new();

    public string SignInFile => Path.Combine(_config.Path, "videomatic", "cli.json");

    /// <param name="arguments">What follows <c>videomatic</c>.</param>
    /// <param name="input">What the person types when asked.</param>
    public async Task<CommandLineRun> RunAsync(string[] arguments, string input = "")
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

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        limit.CancelAfter(Limit);
        using var process = Process.Start(start)!;
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(limit.Token);
            var error = process.StandardError.ReadToEndAsync(limit.Token);
            await process.StandardInput.WriteLineAsync(input.AsMemory(), limit.Token);
            process.StandardInput.Close();
            await process.WaitForExitAsync(limit.Token);
            return new CommandLineRun(process.ExitCode, await output, await error);
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
    }

    public void Dispose() => _config.Dispose();
}
