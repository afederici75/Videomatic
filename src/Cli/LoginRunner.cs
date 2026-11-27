namespace Videomatic.Cli;

/// <summary><c>videomatic login</c>: checks the Access token with the app, then remembers it.</summary>
public sealed class LoginRunner(TextWriter output, SignInStore signIns)
{
    private const string TokenPrompt = "Access token: ";

    private readonly TextWriter _output = output ?? throw new ArgumentNullException(nameof(output));
    private readonly SignInStore _signIns = signIns ?? throw new ArgumentNullException(nameof(signIns));

    public async Task Run(string appAddress, CancellationToken cancellationToken)
    {
        var address = Read(appAddress);
        var token = await new SecretPrompt(_output).Ask(TokenPrompt, cancellationToken);
        var signIn = new SignIn(address, token);
        await using (var services = new ServiceCollection()
            .AddCli(signIn, Messages.TokenRefused)
            .BuildServiceProvider())
        {
            // Reading the list through proves that the app answers there and accepts the token.
            var videos = await services.GetRequiredService<ISender>()
                .Send(new ListVideosQuery(), cancellationToken);
            await foreach (var _ in videos.WithCancellation(cancellationToken))
            {
            }
        }

        await _signIns.Save(signIn, cancellationToken);
        await _output.Say(Messages.SignedIn(address), cancellationToken);
    }

    // The closing slash keeps any path in the address when requests are added to it.
    private static Uri Read(string appAddress) =>
        Uri.TryCreate(appAddress.TrimEnd('/') + '/', UriKind.Absolute, out var address)
            && (address.Scheme == Uri.UriSchemeHttp || address.Scheme == Uri.UriSchemeHttps)
            ? address
            : throw new CommandFailedException(Messages.NotAnAppAddress);
}
