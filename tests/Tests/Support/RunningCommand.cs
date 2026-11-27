using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Videomatic.Tests.Support;

/// <summary>A <c>videomatic</c> program under way.</summary>
public sealed class RunningCommand : IDisposable
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

    private readonly Process _process;
    private readonly StringBuilder _output = new();
    private readonly Task _reading;
    private readonly Task<string> _error;

    public RunningCommand(Process process)
    {
        _process = process ?? throw new ArgumentNullException(nameof(process));
        _reading = Read();
        _error = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>What it has written so far.</summary>
    public string Output
    {
        get
        {
            lock (_output)
            {
                return _output.ToString();
            }
        }
    }

    /// <summary>As Ctrl+C in its terminal does.</summary>
    public void Interrupt() => _process.SafeHandle.Signal(PosixSignal.SIGINT);

    public async Task<CommandLineRun> Finish()
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        limit.CancelAfter(Limit);
        await _process.WaitForExitAsync(limit.Token);
        await _reading;
        return new CommandLineRun(_process.ExitCode, Output, await _error);
    }

    public void Dispose()
    {
        if (!_process.HasExited)
        {
            _process.Kill(entireProcessTree: true);
        }

        _process.Dispose();
    }

    private async Task Read()
    {
        var buffer = new char[256];
        int read;
        while ((read = await _process.StandardOutput.ReadAsync(buffer, TestContext.Current.CancellationToken)) > 0)
        {
            lock (_output)
            {
                _output.Append(buffer, 0, read);
            }
        }
    }
}
