using Microsoft.Extensions.Configuration;

namespace Videomatic.Cli.Client;

/// <summary>Where the app is and the Access token it asks for, from the configuration's <c>Videomatic</c> section.</summary>
public sealed record AppSettings(Uri Address, string Token)
{
    private const string Section = "Videomatic";

    /// <summary>
    /// What <c>appsettings.json</c> next to the program says, then user secrets, then environment variables
    /// such as <c>Videomatic__Token</c>, each overriding the one before.
    /// </summary>
    public static IConfiguration Configure() => new ConfigurationBuilder()
        .SetBasePath(AppContext.BaseDirectory)
        .AddJsonFile("appsettings.json", optional: true)
        .AddUserSecrets(typeof(AppSettings).Assembly, optional: true)
        .AddEnvironmentVariables()
        .Build();

    /// <summary>The settings, or a failure telling the person what to set.</summary>
    public static AppSettings From(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var address = configuration[$"{Section}:Address"];
        var token = configuration[$"{Section}:Token"];
        if (string.IsNullOrWhiteSpace(address) || string.IsNullOrEmpty(token))
        {
            throw new CommandFailedException(Messages.NotSet);
        }

        // The closing slash keeps any path in the address when requests are added to it.
        return Uri.TryCreate(address.TrimEnd('/') + '/', UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
            ? new AppSettings(uri, token)
            : throw new CommandFailedException(Messages.NotAnAppAddress);
    }
}
