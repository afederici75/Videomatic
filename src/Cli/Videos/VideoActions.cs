namespace Videomatic.Cli.Videos;

/// <summary>What each thing the person types about Videos sends, and what it then says.</summary>
public sealed class VideoActions(TextWriter output, TextWriter error, SignInStore signIns)
{
    private const string IdHeading = "ID";
    private const string StateHeading = "State";
    private const int IdWidth = 13;

    private readonly TextWriter _output = output;
    private readonly TextWriter _error = error;
    private readonly SignInStore _signIns = signIns;

    /// <summary><c>videomatic add</c></summary>
    public async Task<int> Add(string address, CancellationToken cancellationToken)
    {
        await using var services = await Connect(cancellationToken);
        var result = await services.GetRequiredService<ISender>()
            .Send(new SubmitVideoCommand(address), cancellationToken);
        if (!result.IsSuccessful())
        {
            await _error.Say(
                string.Join(' ', result.ValidationErrors.Select(refusal => refusal.ErrorMessage)),
                cancellationToken);
            return ExitCode.Error;
        }

        var id = result.Value.ProviderVideoId;
        await _output.Say(
            result.IsCreated() ? Messages.Added(id) : Messages.AlreadyAdded(id), cancellationToken);
        return ExitCode.Success;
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
                await Write(IdHeading, StateHeading, cancellationToken);
                any = true;
            }

            await Write(video.ProviderVideoId, video.State, cancellationToken);
        }

        if (!any)
        {
            await _output.Say(Messages.NoVideos, cancellationToken);
        }

        return ExitCode.Success;
    }

    private async Task<ServiceProvider> Connect(CancellationToken cancellationToken) =>
        new ServiceCollection().AddCli(await _signIns.Read(cancellationToken)).BuildServiceProvider();

    private Task Write(string id, string state, CancellationToken cancellationToken) =>
        _output.Say($"{id,-IdWidth}{state}", cancellationToken);
}
