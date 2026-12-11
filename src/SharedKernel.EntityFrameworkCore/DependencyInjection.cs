using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Videomatic.SharedKernel.EntityFrameworkCore.Outbox;
using Videomatic.SharedKernel.EntityFrameworkCore.Repositories;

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

    /// <summary>
    /// The repository that changes and the one that only reads, for every aggregate, over the given context.
    /// </summary>
    public static IServiceCollection AddRepositories<TDbContext>(this IServiceCollection services)
        where TDbContext : DbContext
    {
        services.AddScoped<DbContext>(provider => provider.GetRequiredService<TDbContext>());
        services.AddScoped(typeof(IRepository<>), typeof(EfRepository<>));
        return services.AddScoped(typeof(IReadRepository<>), typeof(EfReadRepository<>));
    }
}
