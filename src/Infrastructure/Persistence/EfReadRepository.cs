using Ardalis.Specification;
using Ardalis.Specification.EntityFrameworkCore;

namespace Videomatic.Infrastructure.Persistence;

/// <summary>The repository that only reads. Nothing it loads is tracked, as nothing it loads is changed.</summary>
internal sealed class EfReadRepository<T>(VideomaticDbContext database)
    : RepositoryBase<T>(database), IReadRepository<T>
    where T : class, IAggregateRoot
{
    private const string IdProperty = "Id";

    private readonly VideomaticDbContext _database = database ?? throw new ArgumentNullException(nameof(database));

    // The library tracks by default, so tracking is turned off in the three places that load.
    protected override IQueryable<T> ApplySpecification(
        ISpecification<T> specification, bool evaluateCriteriaOnly = false) =>
        base.ApplySpecification(specification, evaluateCriteriaOnly).AsNoTracking();

    // Find always tracks, so this is a query on the key instead.
    public override Task<T?> GetByIdAsync<TId>(TId id, CancellationToken cancellationToken = default) =>
        _database.Set<T>().AsNoTracking()
            .FirstOrDefaultAsync(entity => EF.Property<TId>(entity, IdProperty)!.Equals(id), cancellationToken);

    public override Task<List<T>> ListAsync(CancellationToken cancellationToken = default) =>
        _database.Set<T>().AsNoTracking().ToListAsync(cancellationToken);
}
