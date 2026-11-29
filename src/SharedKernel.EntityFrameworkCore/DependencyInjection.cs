using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Videomatic.SharedKernel.EntityFrameworkCore.Outbox;

namespace Videomatic.SharedKernel.EntityFrameworkCore;

public static class DependencyInjection
{
    /// <summary>
    /// Keeps the events raised by what the context saves in its outbox. The context is added with every
    /// registered <see cref="ISaveChangesInterceptor"/>.
    /// </summary>
    public static IServiceCollection AddDatabaseOutbox<TDbContext>(this IServiceCollection services)
        where TDbContext : OutboxDbContext => services
        .AddScoped<IDomainEventWriter, DatabaseDomainEventWriter<TDbContext>>()
        .AddScoped<ISaveChangesInterceptor, OutboxPublisherInterceptor>();
}
