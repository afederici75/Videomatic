using Videomatic.SharedKernel.EntityFrameworkCore.Conventions;
using Videomatic.SharedKernel.EntityFrameworkCore.Outbox;

namespace Videomatic.SharedKernel.EntityFrameworkCore;

/// <summary>
/// A database context with an outbox. A context that derives from it calls its base when it adds
/// conventions or mappings of its own.
/// </summary>
public abstract class OutboxDbContext(DbContextOptions options) : DbContext(options)
{
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.RegisterStronglyTypedIds(typeof(OutboxDbContext).Assembly);

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration());
}
