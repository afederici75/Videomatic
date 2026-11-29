using System.Transactions;
using Videomatic.SharedKernel.EntityFrameworkCore.Conventions;
using Videomatic.SharedKernel.EntityFrameworkCore.Outbox;
using IsolationLevel = System.Transactions.IsolationLevel;

namespace Videomatic.SharedKernel.EntityFrameworkCore;

/// <summary>
/// A database context that saves the events its entities raised, as rows of an outbox. A context that
/// derives from it calls its base when it adds conventions or mappings of its own.
/// </summary>
public abstract class OutboxDbContext(DbContextOptions options) : DbContext(options)
{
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
        configurationBuilder.RegisterStronglyTypedIds(typeof(OutboxDbContext).Assembly);

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfiguration(new OutboxMessageConfiguration());
}
