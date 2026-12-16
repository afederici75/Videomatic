using System.Diagnostics;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;
using Videomatic.Application;
using Videomatic.Infrastructure.Persistence;
using Videomatic.Infrastructure.Persistence.Interceptors;
using Videomatic.Infrastructure.Media;
using Videomatic.Infrastructure.Vault;
using Videomatic.Infrastructure.YouTube;

namespace Videomatic.Infrastructure;

public static class DependencyInjection
{
    /// <summary>The connection string's name, shared with the development tools that supply it.</summary>
    public const string DatabaseName = "videomatic";

    private const string DatabaseHealthCheckName = "database";

    /// <summary>
    /// The database behind the repositories, the Vault and YouTube. The host says who is asking, with an
    /// <c>IUserContext</c>.
    /// </summary>
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddVault();
        services.AddYouTube();
        services.AddSingleton(provider =>
        {
            var builder = new NpgsqlDataSourceBuilder(
                provider.GetRequiredService<IConfiguration>().GetConnectionString(DatabaseName));
            builder.ConfigureTracing(tracing => tracing
                // Opening a connection would otherwise make a span of its own.
                .EnablePhysicalOpenTracing(false)
                // So would each command that is part of nothing traced, such as the publisher's look for
                // waiting events, every few seconds.
                .ConfigureCommandFilter(_ => Activity.Current is not null));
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
        services.AddRepositories<VideomaticDbContext>();
        services.AddHostedService<DatabaseMigrator>();
        services.AddHealthChecks().AddDbContextCheck<VideomaticDbContext>(DatabaseHealthCheckName);
        services.AddOpenTelemetry().WithTracing(tracing => tracing
            .AddSource(ApplicationTelemetry.Name)
            .AddNpgsql());
        return services;
    }

    /// <summary>
    /// What only the Worker needs: that the folder for audio exists when it starts, so that one that is not
    /// mounted is not taken for one to fill.
    /// </summary>
    public static IServiceCollection ValidateAudioFolder(this IServiceCollection services)
    {
        services.AddSingleton<IValidator<MediaOptions>, MediaOptionsValidator>();
        services.AddSingleton<IValidateOptions<MediaOptions>, ValidateMediaOptions>();
        services.AddOptions<MediaOptions>().ValidateOnStart();
        return services;
    }

    // Registered first, so that an app without a usable Vault stops before it does anything.
    private static void AddVault(this IServiceCollection services)
    {
        services.AddSingleton<IValidator<VaultOptions>, VaultOptionsValidator>();
        services.AddSingleton<IValidateOptions<VaultOptions>, ValidateVaultOptions>();
        services.AddOptions<VaultOptions>().BindConfiguration(VaultOptions.SectionName).ValidateOnStart();
        services.AddHostedService<VaultPreparer>();
        services.AddSingleton<IVault, ObsidianVault>();
    }

    private static void AddYouTube(this IServiceCollection services)
    {
        services.AddOptions<YtDlpOptions>().BindConfiguration(YtDlpOptions.SectionName);
        services.AddSingleton<IVideoProvider, YtDlpDetailsFetcher>();
        services.AddOptions<MediaOptions>().BindConfiguration(MediaOptions.SectionName);
        services.AddSingleton<IAudioDownloader, YtDlpAudioDownloader>();
    }
}
