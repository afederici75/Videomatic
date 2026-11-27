namespace Videomatic.Cli;

/// <summary><c>videomatic list</c>: every Video and its state.</summary>
public sealed class ListRunner(TextWriter output, SignInStore signIns)
{
    private const string IdHeading = "ID";
    private const string StateHeading = "State";
    private const int IdWidth = 13;

    private readonly TextWriter _output = output;
    private readonly SignInStore _signIns = signIns;

    public async Task Run(CancellationToken cancellationToken)
    {
        using var app = new AppClient(await _signIns.Read(cancellationToken));
        var videos = await app.List(cancellationToken);
        if (videos.Count == 0)
        {
            await _output.Say(Messages.NoVideos, cancellationToken);
            return;
        }

        await Write(IdHeading, StateHeading, cancellationToken);
        foreach (var video in videos)
        {
            await Write(video.ProviderVideoId, video.State, cancellationToken);
        }
    }

    private Task Write(string id, string state, CancellationToken cancellationToken) =>
        _output.Say($"{id,-IdWidth}{state}", cancellationToken);
}
