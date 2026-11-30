using System.Reflection;
using System.Security.Claims;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Videomatic.SharedKernel.Behaviors.Logging;
using Videomatic.SharedKernel.Behaviors.Tracing;
using Videomatic.SharedKernel.Behaviors.UnitOfWork;
using Videomatic.SharedKernel.Behaviors.Validation;
using Videomatic.SharedKernel.Events;
using Videomatic.SharedKernel.UserContext;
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
        .AddScoped<ISender, Sender>();

    /// <summary>
    /// Says who is asking in a program that serves no requests: always the same user, who is not
    /// authenticated.
    /// </summary>
    public static IServiceCollection AddStaticUserContext(this IServiceCollection services, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, name)]));
        return services.AddSingleton<IUserContext>(new StaticUserContext(user));
    }

    /// <summary>
    /// Publishes the saved events in the background, and removes the published ones once they are old. Only
    /// the program that is to run their handlers adds it, along with an outbox that reads and removes them,
    /// MediatR and the tracing behavior.
    /// </summary>
    public static IServiceCollection AddOutboxPublisher(this IServiceCollection services)
    {
        services.TryAddSingleton<DomainEventSignal>();
        return services
            .AddScoped<IDomainEventPublisher, MediatrDomainEventPublisher>()
            .AddHostedService<BackgroundDomainEventPublisherService>()
            .AddHostedService<PublishedDomainEventRemovalService>();
    }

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
