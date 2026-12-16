namespace Videomatic.Cli.Login;

/// <summary><c>videomatic login</c>: checks the Access token with the app, then remembers it.</summary>
public sealed class LoginRunner(TextWriter output, SignInStore signIns)
{
    private const string TokenPrompt = "Access token: ";

    private readonly TextWriter _output = output ?? throw new ArgumentNullException(nameof(output));
    private readonly SignInStore _signIns = signIns ?? throw new ArgumentNullException(nameof(signIns));

    public async Task RunAsync(string appAddress, CancellationToken cancellationToken)
    {
        var address = Read(appAddress);
        var token = await new SecretPrompt(_output).AskAsync(TokenPrompt, cancellationToken);
        var signIn = new SignIn(address, token);
        // Reading the list proves that the app answers there and accepts the token.
        await AppClient.Connect(signIn, Messages.TokenRefused).ListVideos(cancellationToken);

        await _signIns.SaveAsync(signIn, cancellationToken);
        await _output.WriteLineAsync(Messages.SignedIn(address));
    }

    // The closing slash keeps any path in the address when requests are added to it.
    private static Uri Read(string appAddress) =>
        Uri.TryCreate(appAddress.TrimEnd('/') + '/', UriKind.Absolute, out var address)
            && (address.Scheme == Uri.UriSchemeHttp || address.Scheme == Uri.UriSchemeHttps)
            ? address
            : throw new CommandFailedException(Messages.NotAnAppAddress);
}
