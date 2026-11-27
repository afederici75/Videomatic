using Videomatic.Infrastructure.Outbox;
using Videomatic.Infrastructure.Persistence.Conventions;

namespace Videomatic.Infrastructure.Persistence;

public sealed class VideomaticDbContext(DbContextOptions<VideomaticDbContext> options) : DbContext(options)
{
    public DbSet<Video> Videos => Set<Video>();

    public DbSet<Job> Jobs => Set<Job>();

    internal DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder
            .RegisterStronglyTypedIds(typeof(Video).Assembly)
            .RegisterStronglyTypedIds(typeof(VideomaticDbContext).Assembly);

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(VideomaticDbContext).Assembly);
}
