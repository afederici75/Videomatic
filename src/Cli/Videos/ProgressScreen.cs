using Spectre.Console;

namespace Videomatic.Cli.Videos;

/// <summary>
/// Puts what is being watched on the screen: redrawn in place in a terminal, and otherwise, such as into a file,
/// as each new line.
/// </summary>
internal static class ProgressScreen
{
    public static Task<int> Run(TextWriter output, Func<Action<IReadOnlyList<string>>, Task<int>> watch)
    {
        if (ReferenceEquals(output, Console.Out) && !Console.IsOutputRedirected)
        {
            // Plain text, so that a title is never read as markup.
            return AnsiConsole.Live(new Text(string.Empty)).StartAsync(live => watch(lines =>
            {
                live.UpdateTarget(new Text(string.Join(Environment.NewLine, lines)));
                live.Refresh();
            }));
        }

        IReadOnlyList<string> shown = [];
        return watch(lines =>
        {
            foreach (var line in lines.Except(shown))
            {
                output.WriteLine(line);
            }

            shown = lines;
        });
    }
}
