using Ardalis.Specification.EntityFrameworkCore;
using Npgsql;

namespace Videomatic.Infrastructure.Persistence;

/// <summary>The repository that changes, over the database. Each write is saved at once, and what it loads is tracked.</summary>
internal sealed class EfRepository<T>(VideomaticDbContext database)
    : RepositoryBase<T>(database), IRepository<T>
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
    /// not put the rest of its Video back as it was. A concurrency token, such as a Video's state, is written
    /// even when unchanged, so that the database refuses the save if it has changed since it was loaded.
    /// </summary>
    /// <exception cref="InvalidOperationException">The aggregate is not tracked.</exception>
    /// <exception cref="DbUpdateConcurrencyException">What was loaded has since changed or gone.</exception>
    public override Task<int> UpdateAsync(T entity, CancellationToken cancellationToken = default)
    {
        var entry = _database.Entry(entity);
        if (entry.State == EntityState.Detached)
        {
            throw new InvalidOperationException("The aggregate given to update was not loaded for changing.");
        }

        // A token is checked only when its row is written, which a change to a child alone would not do.
        foreach (var token in entry.Properties.Where(property => property.Metadata.IsConcurrencyToken))
        {
            token.IsModified = true;
        }

        WriteChangedValuesWhole();
        return SaveChangesAsync(cancellationToken);
    }

    // A value object is one value. Progress saved since this one was loaded must not leave its percentage
    // under the message written now.
    private void WriteChangedValuesWhole()
    {
        foreach (var value in _database.ChangeTracker.Entries()
                     .SelectMany(entry => entry.ComplexProperties)
                     .Where(value => value.IsModified))
        {
            value.IsModified = true;
        }
    }
}
