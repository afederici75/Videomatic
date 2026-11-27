using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using Videomatic.Application;
using Videomatic.Infrastructure.Outbox;
using Videomatic.Infrastructure.Persistence;
using Videomatic.Infrastructure.Persistence.Interceptors;
using Videomatic.Infrastructure.Queue;
using Videomatic.Infrastructure.Vault;
using Videomatic.Infrastructure.YouTube;
using Videomatic.SharedKernel.UserContext;

namespace Videomatic.Infrastructure;

public static class DependencyInjection
{
    /// <summary>The connection string's name, shared with the development tools that supply it.</summary>
    public const string DatabaseName = "videomatic";

    private const string DatabaseHealthCheckName = "database";
    private const string VaultHealthCheckName = "vault";

    /// <summary>
    /// The database behind the repositories, the Vault, YouTube and the background work. The host says
    /// who is asking, with an <c>IUserContext</c>.
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddVault();
        services.AddDatabase();
        services.AddSingleton(provider => YtDlpSettings.Read(provider.GetRequiredService<IConfiguration>()));
        services.AddSingleton<IVideoDetailsFetcher, YtDlpDetailsFetcher>();
        services.AddBackgroundWork();
        services.AddOpenTelemetry()
            .WithTracing(tracing => tracing
                .AddSource(ApplicationTelemetry.Name)
                .AddNpgsql())
            .WithMetrics(metrics => metrics.AddMeter(ApplicationTelemetry.Name));
        return services;
    }

    // First among the hosted services, so that an app without a Vault stops before it does anything.
    private static void AddVault(this IServiceCollection services)
    {
        services.AddSingleton(provider => VaultSettings.Read(provider.GetRequiredService<IConfiguration>()));
        services.AddSingleton<IVault, ObsidianVault>();
        services.AddHostedService<VaultStartupCheck>();
        services.AddHealthChecks().AddCheck<VaultHealthCheck>(VaultHealthCheckName);
    }

    private static void AddDatabase(this IServiceCollection services)
    {
        services.AddSingleton(provider =>
        {
            var builder = new NpgsqlDataSourceBuilder(
                provider.GetRequiredService<IConfiguration>().GetConnectionString(DatabaseName));
            // Opening a connection would otherwise make a span of its own.
            builder.ConfigureTracing(tracing => tracing.EnablePhysicalOpenTracing(false));
            return builder.Build();
        });
        services.AddSingleton<OutboxSignal>();
        // The outbox first, so that the rows it adds are also marked with who made them.
        services.AddScoped<ISaveChangesInterceptor, OutboxInterceptor>();
        services.AddScoped<ISaveChangesInterceptor, AuditableEntityInterceptor>();
        services.AddDbContext<VideomaticDbContext>((provider, options) => options
            .UseNpgsql(provider.GetRequiredService<NpgsqlDataSource>())
            .AddInterceptors(provider.GetServices<ISaveChangesInterceptor>())
            // A failed save is thrown to its caller, who knows whether it was expected, as when one
            // Video is submitted twice at once. Logging it here as an error would raise false alarms.
            .ConfigureWarnings(warnings => warnings.Log(
                (CoreEventId.SaveChangesFailed, LogLevel.Debug),
                (CoreEventId.OptimisticConcurrencyException, LogLevel.Debug),
                (RelationalEventId.CommandError, LogLevel.Debug))));
        services.AddScoped(typeof(IRepository<>), typeof(EfRepository<>));
        services.AddScoped(typeof(IReadRepository<>), typeof(EfRepository<>));
        services.AddHostedService<DatabaseMigrator>();
        services.AddHealthChecks().AddDbContextCheck<VideomaticDbContext>(DatabaseHealthCheckName);
    }

    private static void AddBackgroundWork(this IServiceCollection services)
    {
        services.AddSingleton<WorkerOptions>();
        services.AddScoped<BackgroundUser>();
        services.AddSingleton<JobClaims>();
        services.AddSingleton<LeaseRenewal>();
        services.AddSingleton<JobRunner>();
        services.AddHostedService<VaultWatcher>();
        services.AddHostedService<OutboxDelivery>();
        foreach (var lane in Enum.GetValues<Lane>())
        {
            services.AddSingleton<IHostedService>(
                provider => ActivatorUtilities.CreateInstance<LaneWorker>(provider, lane));
        }
    }
}
