namespace Videomatic.Cli.Videos;

/// <summary>What each thing the person types about Videos sends, and what it then says.</summary>
public sealed class VideoActions(TextWriter output, TextWriter error, SignInStore signIns)
{
    private const string IdHeading = "ID";
    private const string ProviderIdHeading = "Provider ID";
    private const string StateHeading = "State";
    private const string TitleHeading = "Title";
    private const int IdWidth = 6;
    private const int ProviderIdWidth = 13;
    private const int StateWidth = 17;

    private readonly TextWriter _output = output ?? throw new ArgumentNullException(nameof(output));
    private readonly TextWriter _error = error ?? throw new ArgumentNullException(nameof(error));
    private readonly SignInStore _signIns = signIns ?? throw new ArgumentNullException(nameof(signIns));

    /// <summary><c>videomatic videos add</c></summary>
    public async Task<int> Add(string address, CancellationToken cancellationToken)
    {
        await using var services = await Connect(cancellationToken);
        var result = await services.GetRequiredService<ISender>()
            .Send(new SubmitVideoCommand(address), cancellationToken);
        if (!result.IsSuccessful())
        {
            await _error.Say(result.RefusalMessage(), cancellationToken);
            return ExitCode.Error;
        }

        await _output.Say(Messages.Added(result.Value.ProviderVideoId), cancellationToken);
        return ExitCode.Success;
    }

    /// <summary><c>videomatic videos list</c></summary>
    public async Task<int> List(CancellationToken cancellationToken)
    {
        await using var services = await Connect(cancellationToken);
        var result = await services.GetRequiredService<ISender>()
            .Send(new ListVideosQuery(), cancellationToken);
        if (result.Value.Count == 0)
        {
            await _output.Say(Messages.NoVideos, cancellationToken);
            return ExitCode.Success;
        }

        await WriteHeadingsAsync(cancellationToken);
        foreach (var video in result.Value)
        {
            await WriteVideoAsync(video.Id, video.ProviderVideoId, video.State, video.Title, video.Reason, cancellationToken);
        }

        return ExitCode.Success;
    }

    /// <summary><c>videomatic videos get</c></summary>
    public async Task<int> Get(int id, CancellationToken cancellationToken)
    {
        await using var services = await Connect(cancellationToken);
        var result = await services.GetRequiredService<ISender>()
            .Send(new GetVideoQuery(new VideoId(id)), cancellationToken);
        if (!result.IsSuccessful())
        {
            await _error.Say(result.RefusalMessage(), cancellationToken);
            return ExitCode.Error;
        }

        var video = result.Value;
        await WriteHeadingsAsync(cancellationToken);
        await WriteVideoAsync(video.Id, video.ProviderVideoId, video.State, video.Title, video.Reason, cancellationToken);
        return ExitCode.Success;
    }

    private async Task<ServiceProvider> Connect(CancellationToken cancellationToken) =>
        new ServiceCollection().AddCli(await _signIns.Read(cancellationToken)).BuildServiceProvider();

    private Task WriteHeadingsAsync(CancellationToken cancellationToken) =>
        WriteRowAsync(IdHeading, ProviderIdHeading, StateHeading, TitleHeading, cancellationToken);

    // A Video's row, and under its state why it failed or waits.
    private async Task WriteVideoAsync(
        VideoId id, string providerId, string state, string? title, string? reason,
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
