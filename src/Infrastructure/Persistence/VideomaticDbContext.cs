using Microsoft.EntityFrameworkCore;
using Videomatic.Domain.Videos;

namespace Videomatic.Infrastructure.Persistence;

public sealed class VideomaticDbContext(DbContextOptions<VideomaticDbContext> options) : DbContext(options)
{
    public DbSet<Video> Videos => Set<Video>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(VideomaticDbContext).Assembly);
}
