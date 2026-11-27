using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace Videomatic.Api.Authentication;

/// <summary>Lets a request in only when it carries the Install's Access token.</summary>
public sealed partial class AccessTokenAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory loggerFactory,
    UrlEncoder encoder,
    AccessToken accessToken)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, loggerFactory, encoder)
{
    public const string SchemeName = "AccessToken";

    private const string HeaderScheme = "Bearer";

    // One person per Install, so whoever holds its token is that person.
    private const string OwnerName = "owner";

    private readonly AccessToken _accessToken = accessToken ?? throw new ArgumentNullException(nameof(accessToken));

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!AuthenticationHeaderValue.TryParse(Request.Headers.Authorization, out var header)
            || !HeaderScheme.Equals(header.Scheme, StringComparison.OrdinalIgnoreCase)
            || header.Parameter is null
            || !_accessToken.Matches(header.Parameter))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var identity = new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, OwnerName), new Claim(ClaimTypes.Name, OwnerName)],
            SchemeName);
        var principal = new ClaimsPrincipal(identity);
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName)));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        LogRejected(Logger, Request.Method, Request.Path);
        Response.Headers.WWWAuthenticate = HeaderScheme;
        return base.HandleChallengeAsync(properties);
    }

    [LoggerMessage(LogLevel.Warning, "Rejected {Method} {Path}: no valid access token")]
    private static partial void LogRejected(ILogger logger, string method, PathString path);
}
