using Videomatic.Cli.Generated;

namespace Videomatic.Cli.Videos;

/// <summary>What each thing the person types about Videos sends, and what it then says.</summary>
public sealed class VideoActions(TextWriter output, SignInStore signIns)
{
    private const string IdHeading = "ID";
    private const string ProviderIdHeading = "Provider ID";
    private const string StateHeading = "State";
    private const string TitleHeading = "Title";
    private const int IdWidth = 6;
    private const int ProviderIdWidth = 13;
    private const int StateWidth = 17;

    private static readonly TimeSpan AskEvery = TimeSpan.FromSeconds(1);

    private readonly TextWriter _output = output ?? throw new ArgumentNullException(nameof(output));
    private readonly SignInStore _signIns = signIns ?? throw new ArgumentNullException(nameof(signIns));

    /// <summary><c>videomatic videos add</c></summary>
    public async Task<int> Add(string address, CancellationToken cancellationToken)
    {
        var api = await Connect(cancellationToken);
        var added = await api.SubmitVideo(new SubmitVideoCommand(address), cancellationToken);
        var watcher = new ImportWatcher(api, AskEvery);
        return await ProgressScreen.Run(_output, show => watcher.Watch(added, show, cancellationToken));
    }

    /// <summary><c>videomatic videos list</c></summary>
    public async Task List(CancellationToken cancellationToken)
    {
        var api = await Connect(cancellationToken);
        var list = await api.ListVideos(cancellationToken);
        if (list.Items.Count == 0)
        {
            await _output.Say(Messages.NoVideos, cancellationToken);
            return;
        }

        await WriteHeadingsAsync(cancellationToken);
        foreach (var video in list.Items)
        {
            await WriteVideoAsync(video.Id, video.ProviderVideoId, video.State, video.Title, video.Reason, cancellationToken);
        }
    }

    /// <summary><c>videomatic videos get</c></summary>
    public async Task Get(int id, CancellationToken cancellationToken)
    {
        var api = await Connect(cancellationToken);
        var video = await api.GetVideo(id, cancellationToken);
        await WriteHeadingsAsync(cancellationToken);
        await WriteVideoAsync(video.Id, video.ProviderVideoId, video.State, video.Title, video.Reason, cancellationToken);
    }

    private async Task<IVideomaticApi> Connect(CancellationToken cancellationToken) =>
        AppClient.Connect(await _signIns.Read(cancellationToken));

    private Task WriteHeadingsAsync(CancellationToken cancellationToken) =>
        WriteRowAsync(IdHeading, ProviderIdHeading, StateHeading, TitleHeading, cancellationToken);

    // A Video's row, and under its state why it failed or waits.
    private async Task WriteVideoAsync(
        int id, string providerId, string state, string? title, string? reason,
        CancellationToken cancellationToken)
    {
        await WriteRowAsync(id.ToString()!, providerId, state, title, cancellationToken);
        if (reason is not null)
        {
            await WriteRowAsync(string.Empty, string.Empty, reason, null, cancellationToken);
        }
    }

    private Task WriteRowAsync(
        string id, string providerId, string state, string? title, CancellationToken cancellationToken) =>
        _output.Say(
            $"{id,-IdWidth}{providerId,-ProviderIdWidth}{state,-StateWidth}{title}".TrimEnd(), cancellationToken);
}
