namespace Videomatic.Cli.Videos;

/// <summary>What each thing the person types about Videos sends, and what it then says.</summary>
public sealed class VideoActions(TextWriter output, TextWriter error, SignInStore signIns)
{
    private const string IdHeading = "ID";
    private const string StateHeading = "State";
    private const string TitleHeading = "Title";
    private const int IdWidth = 13;
    private const int StateWidth = 11;

    private readonly TextWriter _output = output ?? throw new ArgumentNullException(nameof(output));
    private readonly TextWriter _error = error ?? throw new ArgumentNullException(nameof(error));
    private readonly SignInStore _signIns = signIns ?? throw new ArgumentNullException(nameof(signIns));

    /// <summary><c>videomatic add</c></summary>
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

        var watched = new WatchedImport(
            _output, _error, services.GetRequiredService<ISender>(), services.GetRequiredService<TimeProvider>());
        return await watched.Watch(result.Value, cancellationToken);
    }

    /// <summary><c>videomatic list</c></summary>
    public async Task<int> List(CancellationToken cancellationToken)
    {
        await using var services = await Connect(cancellationToken);
        var videos = await services.GetRequiredService<ISender>()
            .Send(new ListVideosQuery(), cancellationToken);
        var any = false;
        await foreach (var video in videos.WithCancellation(cancellationToken))
        {
            if (!any)
            {
                await Write(IdHeading, StateHeading, TitleHeading, cancellationToken);
                any = true;
            }

            await Write(video.ProviderVideoId, video.State, video.Title, cancellationToken);
            if (video.Reason is not null)
            {
                await Write(string.Empty, video.Reason, null, cancellationToken);
            }
        }

        if (!any)
        {
            await _output.Say(Messages.NoVideos, cancellationToken);
        }

        return ExitCode.Success;
    }

    private async Task<ServiceProvider> Connect(CancellationToken cancellationToken) =>
        new ServiceCollection().AddCli(await _signIns.Read(cancellationToken)).BuildServiceProvider();

    private Task Write(string id, string state, string? title, CancellationToken cancellationToken) => _output.Say(
        $"{id,-IdWidth}{(title is null ? Shown.Line(state) : $"{state,-StateWidth}{Shown.Line(title)}")}",
        cancellationToken);
}
