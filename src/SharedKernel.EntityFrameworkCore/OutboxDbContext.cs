using System.Transactions;
using Videomatic.SharedKernel.EntityFrameworkCore.Conventions;
using Videomatic.SharedKernel.EntityFrameworkCore.Outbox;

namespace Videomatic.SharedKernel.EntityFrameworkCore;

/// <summary>
/// A database context with an outbox. A context that derives from it calls its base when it adds
/// conventions or mappings of its own.
/// </summary>
public abstract class OutboxDbContext(DbContextOptions options) : DbContext(options)
{
    /// <summary>
    /// Saves in a transaction, so that no change is kept without its events, which are written by a save of
    /// their own. Inside a unit of work, such as a command's, the save joins its transaction.
    /// </summary>
    public override async Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        using var transaction = new TransactionScope(
            TransactionScopeOption.Required,
            new TransactionOptions { IsolationLevel = IsolationLevel.ReadCommitted },
            TransactionScopeAsyncFlowOption.Enabled);
        var saved = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        transaction.Complete();
        return saved;
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.RegisterStronglyTypedIds(typeof(OutboxDbContext).Assembly);

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration());
}
