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
    public async Task Submit(string address, CancellationToken cancellationToken)
    {
        var api = await Connect(cancellationToken);
        await Write(await api.SubmitVideo(new SubmitVideoCommand(address), cancellationToken));
    }

    /// <summary><c>videomatic videos list</c></summary>
    public async Task List(CancellationToken cancellationToken)
    {
        var api = await Connect(cancellationToken);
        await Write(await api.ListVideos(cancellationToken));
    }

    /// <summary><c>videomatic videos get</c></summary>
    public async Task Get(int id, CancellationToken cancellationToken)
    {
        var api = await Connect(cancellationToken);
        await Write(await api.GetVideo(id, cancellationToken));
    }

    private async Task<IVideomaticApi> Connect(CancellationToken cancellationToken) =>
        AppClient.Connect(await _signIns.Read(cancellationToken));

    // What the app answered, as it answered it.
    private Task Write<T>(T answer) => _output.WriteLineAsync(JsonSerializer.Serialize(answer, Pretty));
}
