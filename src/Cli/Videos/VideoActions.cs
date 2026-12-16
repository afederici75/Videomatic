using System.Text.Json;
using Microsoft.Extensions.Options;
using Videomatic.Cli.Generated;

namespace Videomatic.Cli.Videos;

/// <summary>What each thing the person types about Videos sends, and what it then says.</summary>
public sealed class VideoActions(TextWriter output, IOptions<VideomaticOptions> options)
{
    private static readonly JsonSerializerOptions Pretty = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private readonly TextWriter _output = output ?? throw new ArgumentNullException(nameof(output));
    private readonly IOptions<VideomaticOptions> _options = options ?? throw new ArgumentNullException(nameof(options));

    /// <summary><c>videomatic videos submit</c></summary>
    public async Task SubmitAsync(string address, CancellationToken cancellationToken)
    {
        var api = Connect();
        await WriteAsync(await api.SubmitVideo(new SubmitVideoCommand(address), cancellationToken));
    }

    /// <summary><c>videomatic videos list</c></summary>
    public async Task ListAsync(CancellationToken cancellationToken)
    {
        var api = Connect();
        await WriteAsync(await api.ListVideos(cancellationToken));
    }

    /// <summary><c>videomatic videos get</c></summary>
    public async Task GetAsync(int id, CancellationToken cancellationToken)
    {
        var api = Connect();
        await WriteAsync(await api.GetVideo(id, cancellationToken));
    }

    private IVideomaticApi Connect() => AppClient.Connect(_options.Value);

    // What the app answered, as it answered it.
    private Task WriteAsync<T>(T answer) => _output.WriteLineAsync(JsonSerializer.Serialize(answer, Pretty));
}
