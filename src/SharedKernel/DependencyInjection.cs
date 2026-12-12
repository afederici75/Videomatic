using System.Reflection;
using System.Security.Claims;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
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
    /// Publishes the saved events of a lane in the background, one at a time. Only the program that is to run
    /// their handlers adds it, along with an outbox that reads them, MediatR and the tracing behavior. A lane is
    /// added for every event type, as each belongs to exactly one.
    /// </summary>
    public static IServiceCollection AddEventLane(this IServiceCollection services, EventLane lane)
    {
        ArgumentNullException.ThrowIfNull(lane);
        services.TryAddSingleton(new EventLaneOptions());
        services.TryAddScoped<IDomainEventPublisher, MediatrDomainEventPublisher>();
        return services.AddSingleton<IHostedService>(provider =>
            ActivatorUtilities.CreateInstance<DomainEventLaneService>(provider, lane));
    }

    /// <summary>Removes the published events once they are old. The program that adds the lanes adds it too.</summary>
    public static IServiceCollection AddPublishedEventRemoval(this IServiceCollection services) =>
        services.AddHostedService<PublishedDomainEventRemovalService>();

    public static IServiceCollection AddTracingBehavior(this IServiceCollection services, ActivitySource source) =>
        services
            .AddSingleton(new TracingBehaviorOptions(source))
            .AddTransient(typeof(IPipelineBehavior<,>), typeof(TracingBehavior<,>));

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
