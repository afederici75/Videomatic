using System.Text.Json;
using Videomatic.Cli.Generated;

namespace Videomatic.Cli.Videos;

/// <summary>What each thing the person types about Videos sends, and what it then says.</summary>
public sealed class VideoActions(TextWriter output, SignInStore signIns)
{
    private static readonly JsonSerializerOptions Pretty = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private readonly TextWriter _output = output ?? throw new ArgumentNullException(nameof(output));
    private readonly SignInStore _signIns = signIns ?? throw new ArgumentNullException(nameof(signIns));

    /// <summary><c>videomatic videos submit</c></summary>
    public async Task SubmitAsync(string address, CancellationToken cancellationToken)
    {
        var api = await ConnectAsync(cancellationToken);
        await WriteAsync(await api.SubmitVideo(new SubmitVideoCommand(address), cancellationToken));
    }

    /// <summary><c>videomatic videos list</c></summary>
    public async Task ListAsync(CancellationToken cancellationToken)
    {
        var api = await ConnectAsync(cancellationToken);
        await WriteAsync(await api.ListVideos(cancellationToken));
    }

    /// <summary><c>videomatic videos get</c></summary>
    public async Task GetAsync(int id, CancellationToken cancellationToken)
    {
        var api = await ConnectAsync(cancellationToken);
        await WriteAsync(await api.GetVideo(id, cancellationToken));
    }

    private async Task<IVideomaticApi> ConnectAsync(CancellationToken cancellationToken) =>
        AppClient.Connect(await _signIns.ReadAsync(cancellationToken));

    // What the app answered, as it answered it.
    private Task WriteAsync<T>(T answer) => _output.WriteLineAsync(JsonSerializer.Serialize(answer, Pretty));
}
