using System.Text;

namespace Videomatic.Cli.Login;

/// <summary>Asks for a secret without showing it on screen.</summary>
public sealed class SecretPrompt(TextWriter output)
{
    private readonly TextWriter _output = output ?? throw new ArgumentNullException(nameof(output));

    public async Task<string> Ask(string prompt, CancellationToken cancellationToken)
    {
        await _output.WriteAsync(prompt.AsMemory(), cancellationToken);
        var typed = Console.IsInputRedirected
            ? await Console.In.ReadLineAsync(cancellationToken) ?? string.Empty
            : ReadHidden(cancellationToken);
        await _output.Say(string.Empty, cancellationToken);
        return typed.Trim();
    }

    private static string ReadHidden(CancellationToken cancellationToken)
    {
        var typed = new StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            cancellationToken.ThrowIfCancellationRequested();
            if (key.Key == ConsoleKey.Enter)
            {
                return typed.ToString();
            }

            if (key.Key == ConsoleKey.Backspace)
            {
                typed.Length = Math.Max(0, typed.Length - 1);
            }
            else if (!char.IsControl(key.KeyChar))
            {
                typed.Append(key.KeyChar);
            }
        }
    }
}
