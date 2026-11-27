using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using Videomatic.Application.Videos;
using Videomatic.Infrastructure.Persistence;

namespace Videomatic.Infrastructure;

public static class InfrastructureServiceCollectionExtensions
{
    /// <summary>The connection string's name, shared with the development tools that supply it.</summary>
    public const string DatabaseName = "videomatic";

    private const string DatabaseHealthCheckName = "database";

    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton(provider =>
        {
            var builder = new NpgsqlDataSourceBuilder(
                provider.GetRequiredService<IConfiguration>().GetConnectionString(DatabaseName));
            // Opening a connection would otherwise make a trace step of its own.
            builder.ConfigureTracing(tracing => tracing.EnablePhysicalOpenTracing(false));
            return builder.Build();
        });
        services.AddDbContext<VideomaticDbContext>((provider, options) => options
            .UseNpgsql(provider.GetRequiredService<NpgsqlDataSource>())
            // A failed save is thrown to its caller, who knows whether it was expected, as when one
            // Video is submitted twice at once. Logging it here as an error would raise false alarms.
            .ConfigureWarnings(warnings => warnings.Log(
                (CoreEventId.SaveChangesFailed, LogLevel.Debug),
                (RelationalEventId.CommandError, LogLevel.Debug))));
        services.AddScoped<IVideoRepository, VideoRepository>();
        services.AddHostedService<DatabaseMigrator>();
        services.AddHealthChecks().AddDbContextCheck<VideomaticDbContext>(DatabaseHealthCheckName);
        return services;
    }
}
