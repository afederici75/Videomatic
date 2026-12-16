namespace Videomatic.Cli.Client;

/// <summary>Where the app is, and the Access token it asks for.</summary>
public sealed class VideomaticOptions
{
    /// <summary>The part of the settings these come from.</summary>
    public const string SectionName = "Videomatic";

    /// <summary>Where the app listens. Empty by default, as the command line cannot guess it.</summary>
    public string Address { get; init; } = string.Empty;

    /// <summary>The Access token the app asks for. Never kept in <c>appsettings.json</c>.</summary>
    public string Token { get; init; } = string.Empty;

    /// <summary>Whether both are set.</summary>
    public bool IsSet => !string.IsNullOrWhiteSpace(Address) && Token.Length > 0;

    /// <summary>Whether <see cref="Address"/> is a web address the app can be asked at.</summary>
    public bool HasWebAddress => TryGetAddress(out _);

    /// <summary>The address with a closing slash, which keeps any path in it when requests are added to it.</summary>
    public bool TryGetAddress(out Uri address) =>
        Uri.TryCreate(Address.TrimEnd('/') + '/', UriKind.Absolute, out address!)
        && (address.Scheme == Uri.UriSchemeHttp || address.Scheme == Uri.UriSchemeHttps);
}
