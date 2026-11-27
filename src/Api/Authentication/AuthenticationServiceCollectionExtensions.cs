using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Videomatic.Infrastructure.Configuration;

namespace Videomatic.Api.Authentication;

public static class AuthenticationServiceCollectionExtensions
{
    /// <summary>Asks for the Access token everywhere, unless an endpoint says otherwise.</summary>
    public static IServiceCollection AddAccessTokenAuthentication(this IServiceCollection services, AccessToken accessToken)
    {
        services.AddSingleton(accessToken);
        services.AddAuthentication(AccessTokenAuthenticationHandler.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, AccessTokenAuthenticationHandler>(
                AccessTokenAuthenticationHandler.SchemeName, configureOptions: null);
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        return services;
    }
}
