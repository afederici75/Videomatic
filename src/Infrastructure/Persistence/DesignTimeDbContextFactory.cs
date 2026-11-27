using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Videomatic.Infrastructure.Persistence;

/// <summary>Lets the migration tool build the model without starting the app or reaching a database.</summary>
internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<VideomaticDbContext>
{
    public VideomaticDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<VideomaticDbContext>().UseNpgsql().Options);
}
