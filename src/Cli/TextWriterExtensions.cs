namespace Videomatic.Cli;

public static class TextWriterExtensions
{
    /// <summary>Writes a line that can be cancelled, which the writer offers only for characters.</summary>
    public static Task Say(this TextWriter writer, string line, CancellationToken cancellationToken) =>
        writer.WriteLineAsync(line.AsMemory(), cancellationToken);
}
