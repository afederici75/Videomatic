namespace Videomatic.Infrastructure.Persistence;

public sealed class VideomaticDbContext(DbContextOptions<VideomaticDbContext> options) : OutboxDbContext(options)
{
    public DbSet<Video> Videos => Set<Video>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        base.ConfigureConventions(configurationBuilder);
        configurationBuilder.RegisterStronglyTypedIds(typeof(Video).Assembly);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(VideomaticDbContext).Assembly);
    }
}
