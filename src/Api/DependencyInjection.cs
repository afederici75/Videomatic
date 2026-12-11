using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Videomatic.Api.Authentication;
using Videomatic.Api.UserContext;

namespace Videomatic.Api;

public static class DependencyInjection
{
    /// <summary>What only a web host needs: the config folder, the Access token, and who is asking.</summary>
    public static WebApplicationBuilder AddApi(this WebApplicationBuilder builder)
    {
        var configFolder = builder.Configuration.AddConfigFolder();
        builder.Services.AddProblemDetails();
        builder.Services.ConfigureHttpJsonOptions(options =>
            options.SerializerOptions.Converters.Add(new StronglyTypedIdJsonConverterFactory()));
        builder.Services.AddExceptionHandler<RefusalExceptionHandler>();
        // Otherwise a request that cannot be read is turned away without a word.
        builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);
        builder.Services.AddAccessTokenAuthentication(configFolder.ReadOrCreateAccessToken());
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<IUserContext, HttpUserContext>();
        return builder;
    }

    public static WebApplication UseApi(this WebApplication app)
    {
        app.UseExceptionHandler();
        app.UseMiddleware<RejectedRequestMiddleware>();
        app.UseAuthentication();
        app.UseAuthorization();
        return app;
    }

    /// <summary>Asks for the Access token everywhere, unless an endpoint says otherwise.</summary>
    private static void AddAccessTokenAuthentication(this IServiceCollection services, AccessToken accessToken)
    {
        services.AddSingleton(accessToken);
        services.AddAuthentication(AccessTokenAuthenticationHandler.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, AccessTokenAuthenticationHandler>(
                AccessTokenAuthenticationHandler.SchemeName, configureOptions: null);
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
    }
}
