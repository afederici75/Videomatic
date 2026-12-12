using Microsoft.Extensions.DependencyInjection;

using Videomatic.Application.Videos.EventHandlers;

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
        services.AddScoped<IHandlingLease, VideoJobLease>();
        return services;
    }
}
