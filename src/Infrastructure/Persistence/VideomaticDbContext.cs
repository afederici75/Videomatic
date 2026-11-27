using Videomatic.Infrastructure.Persistence.Conventions;

namespace Videomatic.Infrastructure.Persistence;

public sealed class VideomaticDbContext(DbContextOptions<VideomaticDbContext> options) : DbContext(options)
{
    public DbSet<Video> Videos => Set<Video>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.RegisterStronglyTypedIds(typeof(Video).Assembly);

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(VideomaticDbContext).Assembly);
}
