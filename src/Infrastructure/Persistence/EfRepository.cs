using Ardalis.Specification.EntityFrameworkCore;
using Npgsql;

namespace Videomatic.Infrastructure.Persistence;

/// <summary>The repositories over the database. Each write is saved at once.</summary>
internal sealed class EfRepository<T>(VideomaticDbContext database)
    : RepositoryBase<T>(database), IRepository<T>, IReadRepository<T>
    where T : class, IAggregateRoot
{
    private readonly VideomaticDbContext _database = database ?? throw new ArgumentNullException(nameof(database));

    /// <exception cref="DuplicateException">Another has made the same change first.</exception>
    public override async Task<int> UpdateAsync(T entity, CancellationToken cancellationToken = default)
    {
        try
        {
            return await base.UpdateAsync(entity, cancellationToken);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            // So that a later save does not try it again.
            _database.Entry(entity).State = EntityState.Detached;
            throw new DuplicateException(exception);
        }
    }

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
}
