using System.Transactions;
using Videomatic.Infrastructure.Outbox;
using Videomatic.Infrastructure.Persistence.Conventions;
using IsolationLevel = System.Transactions.IsolationLevel;

namespace Videomatic.Infrastructure.Persistence;

public sealed class VideomaticDbContext(DbContextOptions<VideomaticDbContext> options) : DbContext(options)
{
    public DbSet<Video> Videos => Set<Video>();

    /// <summary>
    /// Saves the changes and the events they raised, which the database keeps or refuses together. Every
    /// asynchronous save passes through here.
    /// </summary>
    public override async Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        // Found before the save, which stops tracking whatever it removes.
        var raisers = ChangeTracker.Entries<IHasDomainEvents>().Select(entry => entry.Entity).ToList();
        // Joins the command's transaction where there is one.
        using var transaction = new TransactionScope(
            TransactionScopeOption.Required,
            new TransactionOptions { IsolationLevel = IsolationLevel.ReadCommitted },
            TransactionScopeAsyncFlowOption.Enabled);
        var saved = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);

        // Read after the save, which is when a new aggregate has its ID.
        var messages = raisers.SelectMany(raiser => raiser.DomainEvents).Select(OutboxMessage.Create).ToList();
        if (messages.Count > 0)
        {
            AddRange(messages);
            await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
            raisers.ForEach(raiser => raiser.ClearDomainEvents());
        }

        transaction.Complete();
        return saved;
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.RegisterStronglyTypedIds(typeof(Video).Assembly, typeof(VideomaticDbContext).Assembly);

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(VideomaticDbContext).Assembly);
}
