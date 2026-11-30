using Microsoft.Extensions.DependencyInjection;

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
        // Tracing first, so that the log lines fall inside the span.
        services.AddTracingBehavior(ApplicationTelemetry.Traces);
        services.AddLoggingBehavior();
        services.AddValidationBehavior([ApplicationAssembly.Instance]);
        // Last, so that the transaction holds only the handler's work.
        services.AddUnitOfWorkBehavior();
        return services;
    }
}
