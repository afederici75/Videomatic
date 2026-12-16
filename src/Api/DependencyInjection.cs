using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Videomatic.Api.Authentication;
using Videomatic.Api.UserContext;
using Microsoft.Extensions.Options;

namespace Videomatic.Api;

public static class DependencyInjection
{
    private const string BearerScheme = "Bearer";

    /// <summary>What the API's description of its endpoints depends on, which needs nothing from outside.</summary>
    public static WebApplicationBuilder AddApiDescription(this WebApplicationBuilder builder)
    {
        builder.Services.AddOpenApi(options =>
        {
            // A nested type is named after its outer one, or every command's Response would be one schema.
            options.CreateSchemaReferenceId = type =>
                type.Type.DeclaringType is { } outer && !type.Type.IsGenericType
                    ? outer.Name + type.Type.Name
                    : OpenApiOptions.CreateDefaultSchemaReferenceId(type);
            options.AddDocumentTransformer((document, _, _) =>
            {
                // So that the page asks for the Access token and sends it with every request.
                document.Components ??= new OpenApiComponents();
                document.Components.SecuritySchemes = new Dictionary<string, IOpenApiSecurityScheme>
                {
                    [BearerScheme] = new OpenApiSecurityScheme { Type = SecuritySchemeType.Http, Scheme = "bearer" },
                };
                document.Security = [new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference(BearerScheme, document)] = [] }];
                return Task.CompletedTask;
            });
        });
        // A number is only ever a number, so that an ID is described as one and not also as text.
        builder.Services.ConfigureHttpJsonOptions(options =>
            options.SerializerOptions.NumberHandling = JsonNumberHandling.Strict);
        return builder;
    }

    /// <summary>What only a running web host needs: the Access token, and who is asking.</summary>
    public static WebApplicationBuilder AddApi(this WebApplicationBuilder builder)
    {
        builder.Services.AddProblemDetails();
        builder.Services.AddExceptionHandler<RefusalExceptionHandler>();
        // Otherwise a request that cannot be read is turned away without a word.
        builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true);
        builder.Services.AddAccessTokenAuthentication();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<IUserContext, HttpUserContext>();
        return builder;
    }

    public static WebApplication UseApi(this WebApplication app)
    {
        // First, so that it sees the status the person gets.
        app.UseMiddleware<RequestLogMiddleware>();
        app.UseExceptionHandler();
        app.UseMiddleware<RejectedRequestMiddleware>();
        app.UseAuthentication();
        app.UseAuthorization();
        return app;
    }

    /// <summary>Asks for the Access token everywhere, unless an endpoint says otherwise.</summary>
    private static void AddAccessTokenAuthentication(this IServiceCollection services)
    {
        services.AddOptions<AccessTokenOptions>()
            .BindConfiguration(AccessTokenOptions.SectionName)
            .Validate(
                options => !string.IsNullOrWhiteSpace(options.Token),
                $"No Access token is set. Set {AccessTokenOptions.TokenKey} in user secrets, or in the environment "
                + "variable Videomatic__Token.")
            .ValidateOnStart();
        services.AddSingleton(provider => new AccessToken(provider.GetRequiredService<IOptions<AccessTokenOptions>>().Value.Token));
        services.AddAuthentication(AccessTokenAuthenticationHandler.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, AccessTokenAuthenticationHandler>(
                AccessTokenAuthenticationHandler.SchemeName, configureOptions: null);
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
    }
}
