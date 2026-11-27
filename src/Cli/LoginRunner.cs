namespace Videomatic.Cli;

/// <summary><c>videomatic login</c>: checks the Access token with the app, then remembers it.</summary>
public sealed class LoginRunner(TextWriter output, SignInStore signIns)
{
    private const string TokenPrompt = "Access token: ";

    private readonly TextWriter _output = output;
    private readonly SignInStore _signIns = signIns;

    public async Task Run(string appAddress, CancellationToken cancellationToken)
    {
        var address = Read(appAddress);
        var token = await new SecretPrompt(_output).Ask(TokenPrompt, cancellationToken);
        var signIn = new SignIn(address, token);
        using (var app = new AppClient(signIn, Messages.TokenRefused))
        {
            await app.List(cancellationToken);
        }

        await _signIns.Save(signIn, cancellationToken);
        await _output.WriteLineAsync($"Signed in to {Messages.Shown(address)}.");
    }

    // The closing slash keeps any path in the address when requests are added to it.
    private static Uri Read(string appAddress) =>
        Uri.TryCreate(appAddress.TrimEnd('/') + '/', UriKind.Absolute, out var address)
            && (address.Scheme == Uri.UriSchemeHttp || address.Scheme == Uri.UriSchemeHttps)
            ? address
            : throw new CommandFailedException(Messages.NotAnAppAddress);
}
