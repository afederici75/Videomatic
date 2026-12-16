using System.Diagnostics;
using System.Reflection;

namespace Videomatic.Tests.Support;

/// <summary>The real <c>videomatic</c> program, run as a person would, with the settings it is given.</summary>
public sealed class CommandLineProcess
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    private const string PathKey = "CommandLinePath";

    private static readonly string Program = typeof(CommandLineProcess).Assembly
        .GetCustomAttributes<AssemblyMetadataAttribute>()
        .Single(attribute => attribute.Key == PathKey)
        .Value!;

    /// <summary>Where the app is, as the <c>Videomatic__Address</c> setting; none when not set.</summary>
    public string? Address { get; set; }

    /// <summary>The Access token, as the <c>Videomatic__Token</c> setting; none when not set.</summary>
    public string? Token { get; set; }

    /// <param name="arguments">What follows <c>videomatic</c>.</param>
    public async Task<CommandLineRun> RunAsync(string[] arguments)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        start.ArgumentList.Add(Program);
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        // Whatever this computer sets must not reach the program.
        Set(start, "Videomatic__Address", Address);
        Set(start, "Videomatic__Token", Token);

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        limit.CancelAfter(Limit);
        using var process = Process.Start(start)!;
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(limit.Token);
            var error = process.StandardError.ReadToEndAsync(limit.Token);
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

    private static void Set(ProcessStartInfo start, string name, string? value)
    {
        if (value is null)
        {
            start.Environment.Remove(name);
        }
        else
        {
            start.Environment[name] = value;
        }
    }
}
