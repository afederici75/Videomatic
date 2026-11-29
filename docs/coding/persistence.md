# Persistence

Entity Framework stays in `Infrastructure`.

## Repositories

- `IRepository<T>` saves and changes. What it loads is tracked.
- `IReadRepository<T>` only reads. Nothing it loads is tracked.
- So in a command, load what you will change through `IRepository`.
- A repository saves as it adds, updates or deletes.
- `UpdateAsync` writes only what changed of what the repository loaded, so that saving one value does not put the others back as they were. One that is not tracked is refused.
- A [value object](value-objects.md) that changed in part is written whole, so that no value saved meanwhile is left inside it.
- For an aggregate with a [version](#versions), `UpdateAsync` also writes its own row, even when only a child changed, so that the version is checked and the row says who last changed the aggregate.
- Saving what may be saved only once throws `DuplicateException`, and detaches the entity so that a later save does not try it again.

The library tracks by default, so the read repository turns it off in three places:

```csharp
internal sealed class EfReadRepository<T>(AppDbContext database)
    : RepositoryBase<T>(database), IReadRepository<T>
    where T : class, IAggregateRoot
{
    private readonly AppDbContext _database = database ?? throw new ArgumentNullException(nameof(database));

    protected override IQueryable<T> ApplySpecification(
        ISpecification<T> specification, bool evaluateCriteriaOnly = false) =>
        base.ApplySpecification(specification, evaluateCriteriaOnly).AsNoTracking();

    // Find always tracks, so this is a query on the key instead.
    public override Task<T?> GetByIdAsync<TId>(TId id, CancellationToken cancellationToken = default) =>
        _database.Set<T>().AsNoTracking()
            .FirstOrDefaultAsync(entity => EF.Property<TId>(entity, IdProperty)!.Equals(id), cancellationToken);

    public override Task<List<T>> ListAsync(CancellationToken cancellationToken = default) =>
        _database.Set<T>().AsNoTracking().ToListAsync(cancellationToken);

    private const string IdProperty = "Id";
}
```

## Mapping

- One `IEntityTypeConfiguration<T>` for each aggregate and entity, in `Persistence/Configurations/`, found from the assembly.
- [Typed IDs](typed-ids.md) are converted by a convention for the whole model. Never convert one property by property.
- The database assigns keys.
- A child [entity](entities.md) is included automatically, so that it is always loaded with its aggregate.
- A [value object](value-objects.md) is a complex property, with each of its properties named.
- An enumeration is saved as its name.
- A unique index guards whatever must be unique.

## Versions

- An aggregate that more than one may change at once has a version, which the [aggregate](aggregates.md#versions) raises.
- It is mapped as a concurrency token, so the database refuses to save an aggregate whose version changed since it was loaded.
- Save a change to one through `UpdateAsync` only, as the other ways of saving do not keep these rules.
- Nothing retries a refused save. It throws `DbUpdateConcurrencyException`, unless a unique index refuses it first.

## Who and when

- Entities implement `IAuditableEntity` explicitly, so that its `RecordCreation` and `RecordUpdate` do not show on an aggregate.
- A save interceptor calls them with the user and a `TimeProvider`. Handlers never do.
- They raise no events.

## Events

- An aggregate and its [domain events](domain-events.md) are saved in one transaction.
