namespace Videomatic.Cli;

/// <summary><c>videomatic add</c>: submits a video's address.</summary>
public sealed class AddRunner(TextWriter output, SignInStore signIns)
{
    private readonly TextWriter _output = output;
    private readonly SignInStore _signIns = signIns;

    public async Task Run(string videoAddress, CancellationToken cancellationToken)
    {
        using var app = new AppClient(await _signIns.Read(cancellationToken));
        var added = await app.Add(videoAddress, cancellationToken);
        var id = added.Video.ProviderVideoId;
        await _output.Say(
            added.IsNew ? Messages.Added(id) : Messages.AlreadyAdded(id), cancellationToken);
    }
}
