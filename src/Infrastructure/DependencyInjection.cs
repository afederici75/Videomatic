using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Npgsql;
using Videomatic.Application;
using Videomatic.Infrastructure.Persistence;
using Videomatic.Infrastructure.Persistence.Interceptors;

namespace Videomatic.Infrastructure;

public static class DependencyInjection
{
    /// <summary>The connection string's name, shared with the development tools that supply it.</summary>
    public const string DatabaseName = "videomatic";

    private const string DatabaseHealthCheckName = "database";

    /// <summary>The database behind the repositories. The host says who is asking, with an <c>IUserContext</c>.</summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton(provider =>
        {
            var builder = new NpgsqlDataSourceBuilder(
                provider.GetRequiredService<IConfiguration>().GetConnectionString(DatabaseName));
            // Opening a connection would otherwise make a span of its own.
            builder.ConfigureTracing(tracing => tracing.EnablePhysicalOpenTracing(false));
            return builder.Build();
        });
        services.AddScoped<ISaveChangesInterceptor, AuditableEntityInterceptor>();
        services.AddDatabaseOutbox<VideomaticDbContext>();
        services.AddDbContext<VideomaticDbContext>((provider, options) => options
            .UseNpgsql(provider.GetRequiredService<NpgsqlDataSource>())
            .AddInterceptors(provider.GetServices<ISaveChangesInterceptor>())
            // A failed save is thrown to its caller, who knows whether it was expected, as when one
            // Video is submitted twice at once. Logging it here as an error would raise false alarms.
            .ConfigureWarnings(warnings => warnings.Log(
                (CoreEventId.SaveChangesFailed, LogLevel.Debug),
                (RelationalEventId.CommandError, LogLevel.Debug))));
        services.AddScoped(typeof(IRepository<>), typeof(EfRepository<>));
        services.AddScoped(typeof(IReadRepository<>), typeof(EfRepository<>));
        services.AddHostedService<DatabaseMigrator>();
        services.AddHealthChecks().AddDbContextCheck<VideomaticDbContext>(DatabaseHealthCheckName);
        services.AddOpenTelemetry().WithTracing(tracing => tracing
            .AddSource(ApplicationTelemetry.Name)
            .AddNpgsql());
        return services;
    }
}
