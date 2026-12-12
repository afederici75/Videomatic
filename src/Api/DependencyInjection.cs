using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;
using Videomatic.Api.Authentication;
using Videomatic.Api.UserContext;
using Videomatic.Infrastructure.Configuration;

namespace Videomatic.Api;

public static class DependencyInjection
{
    private const string BearerScheme = "Bearer";

    /// <summary>What only a web host needs: the config folder, the Access token, and who is asking.</summary>
    public static WebApplicationBuilder AddApi(this WebApplicationBuilder builder)
    {
        var configFolder = builder.Configuration.AddConfigFolder();
        builder.Services.AddProblemDetails();
        builder.Services.AddOpenApi(options =>
        {
            // A nested type is named after its outer one, or every command's Response would be one schema.
            options.CreateSchemaReferenceId = type =>
                type.Type.DeclaringType is { } outer && !type.Type.IsGenericType
                    ? outer.Name + type.Type.Name
                    : OpenApiOptions.CreateDefaultSchemaReferenceId(type);
            // A typed ID travels as the bare number inside it, so that is how it is described.
            options.AddSchemaTransformer((schema, context, _) =>
            {
                if (context.JsonTypeInfo.Type.IsAssignableTo(typeof(IStronglyTypedId<int>)))
                {
                    schema.Type = JsonSchemaType.Integer;
                    schema.Format = "int32";
                    schema.Properties = null;
                }

                return Task.CompletedTask;
            });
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
        // First, so that it sees the status the person gets.
        app.UseMiddleware<RequestLogMiddleware>();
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
