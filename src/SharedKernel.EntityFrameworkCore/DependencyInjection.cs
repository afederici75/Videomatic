using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Videomatic.SharedKernel.EntityFrameworkCore.Outbox;

namespace Videomatic.SharedKernel.EntityFrameworkCore;

public static class DependencyInjection
{
    /// <summary>
    /// Keeps the events raised by what the context saves in its outbox. The context is added with every
    /// registered <see cref="ISaveChangesInterceptor"/>.
    /// </summary>
    public static IServiceCollection AddDatabaseOutbox<TDbContext>(this IServiceCollection services)
        where TDbContext : OutboxDbContext
    {
        services.TryAddSingleton<DomainEventSignal>();
        return services
            .AddScoped<IDomainEventWriter, DatabaseDomainEventWriter<TDbContext>>()
            .AddScoped<IDomainEventReader, DatabaseDomainEventReader<TDbContext>>()
            .AddScoped<IDomainEventRemover, DatabaseDomainEventRemover<TDbContext>>()
            .AddScoped<ISaveChangesInterceptor, OutboxPublisherInterceptor>();
    }
}
