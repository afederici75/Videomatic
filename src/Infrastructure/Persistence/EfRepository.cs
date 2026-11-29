using Ardalis.Specification.EntityFrameworkCore;
using Npgsql;

namespace Videomatic.Infrastructure.Persistence;

/// <summary>The repositories over the database. Each write is saved at once.</summary>
internal sealed class EfRepository<T>(VideomaticDbContext database)
    : RepositoryBase<T>(database), IRepository<T>, IReadRepository<T>
    where T : class, IAggregateRoot
{
    private readonly VideomaticDbContext _database = database ?? throw new ArgumentNullException(nameof(database));

    /// <exception cref="DuplicateException">The database already keeps one like it.</exception>
    public override async Task<T> AddAsync(T entity, CancellationToken cancellationToken = default)
    {
        try
        {
            return await base.AddAsync(entity, cancellationToken);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // So that a later save does not try it again.
            _database.Entry(entity).State = EntityState.Detached;
            throw new DuplicateException(exception);
        }
    }

    /// <summary>
    /// Writes only what changed of what was loaded here, so that saving one Job's progress or lease does
    /// not put the rest of its Video back as it was. The aggregate's own row is written too, whatever
    /// changed, so that the database checks its version and refuses one saved since it was loaded.
    /// </summary>
    /// <exception cref="InvalidOperationException">The aggregate is not tracked.</exception>
    /// <exception cref="DbUpdateConcurrencyException">The aggregate was saved since it was loaded.</exception>
    public override Task<int> UpdateAsync(T entity, CancellationToken cancellationToken = default)
    {
        var entry = _database.Entry(entity);
        if (entry.State == EntityState.Detached)
        {
            throw new InvalidOperationException("The aggregate given to update was not loaded for changing.");
        }

        // A version is checked only when its row is written, which a change to a child alone would not do.
        foreach (var version in entry.Properties.Where(property => property.Metadata.IsConcurrencyToken))
        {
            version.IsModified = true;
        }

        return SaveChangesAsync(cancellationToken);
    }
}
