using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Videomatic.Infrastructure.Vault;

/// <summary>
/// What the app reads back from a note: only the ID and the title. Obsidian rewrites properties in its
/// own style when the person edits them, so they are read as YAML.
/// </summary>
internal sealed record NoteProperties(string Id, string? Title)
{
    private const string Fence = "---";

    // Far longer than any note's properties; a file that goes on past it is not one of ours.
    private const int MostLines = 500;

    /// <returns>The properties, or not found for a file that carries no ID or is no longer there.</returns>
    /// <exception cref="IOException">The file cannot be read.</exception>
    public static async Task<Result<NoteProperties>> Read(string path, CancellationToken cancellationToken)
    {
        var yaml = new List<string>();
        try
        {
            using var reader = new StreamReader(path);
            if (await reader.ReadLineAsync(cancellationToken) != Fence)
            {
                return Result.NotFound();
            }

            while (await reader.ReadLineAsync(cancellationToken) is { } line)
            {
                if (line == Fence)
                {
                    return Parse(string.Join('\n', yaml));
                }

                if (yaml.Count == MostLines)
                {
                    return Result.NotFound();
                }

                yaml.Add(line);
            }

            return Result.NotFound();
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return Result.NotFound();
        }
    }

    private static Result<NoteProperties> Parse(string yaml)
    {
        var stream = new YamlStream();
        try
        {
            using var reader = new StringReader(yaml);
            stream.Load(reader);
        }
        catch (YamlException)
        {
            return Result.NotFound();
        }

        if (stream.Documents is not [{ RootNode: YamlMappingNode properties }])
        {
            return Result.NotFound();
        }

        var id = Text(properties, VideoNote.IdProperty);
        return id is null
            ? Result.NotFound()
            : new NoteProperties(id, Text(properties, VideoNote.TitleProperty));
    }

    private static string? Text(YamlMappingNode properties, string name) =>
        properties.Children.TryGetValue(new YamlScalarNode(name), out var node)
            && node is YamlScalarNode { Value: { Length: > 0 } value }
            ? value
            : null;
}
