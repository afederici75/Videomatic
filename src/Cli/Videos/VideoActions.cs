using System.Globalization;
using Videomatic.Cli.Generated;

namespace Videomatic.Cli.Videos;

/// <summary>What each thing the person types about Videos sends, and what it then says.</summary>
public sealed class VideoActions(TextWriter output, SignInStore signIns)
{
    private readonly TextWriter _output = output ?? throw new ArgumentNullException(nameof(output));
    private readonly SignInStore _signIns = signIns ?? throw new ArgumentNullException(nameof(signIns));

    /// <summary><c>videomatic videos submit</c></summary>
    public async Task Submit(string address, CancellationToken cancellationToken)
    {
        var api = await Connect(cancellationToken);
        var video = await api.SubmitVideo(new SubmitVideoCommand(address), cancellationToken);
        await _output.Say(Messages.Submitted(video.Id, video.ProviderVideoId), cancellationToken);
    }

    /// <summary><c>videomatic videos list</c></summary>
    public async Task List(CancellationToken cancellationToken)
    {
        var api = await Connect(cancellationToken);
        var list = await api.ListVideos(cancellationToken);
        await WriteTableAsync(
            [.. list.Items.Select(video => (video.Id, video.ProviderVideoId, video.State, video.Title, video.Reason))],
            cancellationToken);
    }

    /// <summary><c>videomatic videos get</c></summary>
    public async Task Get(int id, CancellationToken cancellationToken)
    {
        var api = await Connect(cancellationToken);
        var video = await api.GetVideo(id, cancellationToken);
        await WriteTableAsync([(video.Id, video.ProviderVideoId, video.State, video.Title, video.Reason)], cancellationToken);
    }

    private async Task<IVideomaticApi> Connect(CancellationToken cancellationToken) =>
        AppClient.Connect(await _signIns.Read(cancellationToken));

    // One row for each Video, its columns as wide as their longest value. A Video that failed or waits for
    // another attempt says why after its state.
    private async Task WriteTableAsync(
        (int Id, string ProviderId, string State, string? Title, string? Reason)[] videos,
        CancellationToken cancellationToken)
    {
        string[][] rows =
        [
            ["ID", "Provider ID", "Title", "State"],
            .. videos.Select(video => new[]
            {
                video.Id.ToString(CultureInfo.InvariantCulture),
                video.ProviderId,
                video.Title ?? string.Empty,
                video.Reason is null ? video.State : $"{video.State} ({video.Reason})",
            }),
        ];
        var widths = Enumerable.Range(0, 3).Select(column => rows.Max(row => row[column].Length) + 2).ToArray();
        foreach (var row in rows)
        {
            var line = $"{row[0].PadRight(widths[0])}{row[1].PadRight(widths[1])}{row[2].PadRight(widths[2])}{row[3]}";
            await _output.Say(line.TrimEnd(), cancellationToken);
        }
    }
}
