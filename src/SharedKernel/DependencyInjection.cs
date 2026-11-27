using System.Reflection;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Videomatic.SharedKernel.Behaviors.Logging;
using Videomatic.SharedKernel.Behaviors.Tracing;
using Videomatic.SharedKernel.Behaviors.UnitOfWork;
using Videomatic.SharedKernel.Behaviors.Validation;
using Videomatic.SharedKernel.Events;
using ISender = Videomatic.SharedKernel.CQRS.ISender;

namespace Videomatic.SharedKernel;

/// <summary>
/// The kernel's registrations, one for each concern. Behaviors run in the order they are
/// registered, the first one outermost.
/// </summary>
public static class DependencyInjection
{
    /// <summary>What every program that sends requests needs.</summary>
    public static IServiceCollection AddCore(this IServiceCollection services) => services
        .AddSingleton(TimeProvider.System)
        .AddScoped<ISender, Sender>()
        .AddScoped<IEventPublisher, EventPublisher>();

    public static IServiceCollection AddTracingBehavior(this IServiceCollection services, ActivitySource source) =>
        services
            .AddSingleton(new TracingBehaviorOptions(source))
            .AddTransient(typeof(IPipelineBehavior<,>), typeof(TracingBehavior<,>));

    public static IServiceCollection AddLoggingBehavior(this IServiceCollection services) =>
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>));

    public static IServiceCollection AddUnitOfWorkBehavior(this IServiceCollection services) =>
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(UnitOfWorkBehavior<,>));

    public static IServiceCollection AddValidationBehavior(
        this IServiceCollection services, IEnumerable<Assembly> assembliesWithValidators)
    {
        services.AddTransient(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
        var validators = assembliesWithValidators.SelectMany(
            assembly => AssemblyScanner.FindValidatorsInAssembly(assembly, includeInternalTypes: true));
        foreach (var validator in validators)
        {
            services.AddScoped(validator.InterfaceType, validator.ValidatorType);
        }

        return services;
    }
}
