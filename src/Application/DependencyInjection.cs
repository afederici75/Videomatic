using Microsoft.Extensions.DependencyInjection;
using Videomatic.Application.Videos.Services;

namespace Videomatic.Application;

public static class DependencyInjection
{
    /// <summary>
    /// The commands, queries and event handlers, with what every one of them passes through.
    /// </summary>
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddCore();
        services.AddMediatR(options =>
        {
            options.RegisterServicesFromAssembly(ApplicationAssembly.Instance);
            options.NotificationPublisherType = typeof(TelemetryNotificationPublisher);
        });
        // First, so that the span holds the validation and the transaction.
        services.AddTracingBehavior(ApplicationTelemetry.Traces);
        services.AddValidationBehavior([ApplicationAssembly.Instance]);
        // Last, so that the transaction holds only the handler's work.
        services.AddUnitOfWorkBehavior();
        return services;
    }

    /// <summary>
    /// Runs the Jobs in the background. Only the program that is to do that work adds it, along with the
    /// repositories and the Vault.
    /// </summary>
    public static IServiceCollection AddJobWorker(this IServiceCollection services) => services
        .AddScoped<DetailsJobRunner>()
        .AddHostedService<JobWorker<DetailsJobRunner>>();
}
