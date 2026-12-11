# Persistence

> **Draft.** Still being reworked. Follow it until a better version replaces it.

Entity Framework stays in `Infrastructure` and `SharedKernel.EntityFrameworkCore`, which holds what any app would need.

## Repositories

- `IRepository<T>` saves and changes. What it loads is tracked.
- `IReadRepository<T>` only reads. Nothing it loads is tracked.
- So in a command, load what you will change through `IRepository`.
- A repository saves as it adds, updates or deletes.
- `UpdateAsync` writes only what changed of what the repository loaded, so that saving one value does not put the others back as they were. One that is not tracked is refused.
- A [value object](../value-objects.md) that changed in part is written whole, so that no value saved meanwhile is left inside it.
- For an aggregate with a [concurrency token](#changes-saved-meanwhile), `UpdateAsync` also writes its own row, even when only a child changed, so that the token is checked and the row says who last changed the aggregate.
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
- [Typed IDs](../typed-ids.md) are converted by a convention for the whole model. Never convert one property by property. The context names the domain's assembly, and calls its base for the shared kernel's own.
- The database assigns keys.
- A child [entity](../entities.md) is included automatically, so that it is always loaded with its aggregate.
- A [value object](../value-objects.md) is a complex property, with each of its properties named.
- An enumeration is saved as its name.
- A unique index guards whatever must be unique.

## Changes saved meanwhile

- An aggregate that two may change at once maps its status as a concurrency token, so the database refuses to save it if the status has changed since it was loaded.
- Save a change to one through `UpdateAsync` only, as the other ways of saving do not keep these rules.
- Nothing retries a refused save. It throws `DbUpdateConcurrencyException`, unless a unique index refuses it first.

## Who and when

- Entities implement `IAuditableEntity` explicitly, so that its `RecordCreation` and `RecordUpdate` do not show on an aggregate.
- A save interceptor calls them with the user and a `TimeProvider`. Handlers never do.
- They raise no events.

## Work done later

- An entity that is work to be done later, such as a Job, implements `ITraceable`, with `TrackTrace` explicit.
- A save interceptor gives it the span it was added in, and whatever does the work starts its span under that one. Handlers never do.

## Events

- An aggregate and its [domain events](../domain-events.md) are saved in one transaction.
- `OutboxDbContext` gives every asynchronous save that transaction, so nothing has to remember to. The interceptor starts none.
- A unit of work, such as the command's, keeps several saves together. A save inside one joins its transaction.
- The shared kernel's `OutboxPublisherInterceptor` runs after each save, which is when a new aggregate's ID is known. The events are forgotten by their entities and written by an `IDomainEventWriter`, as one outbox row each.
- The app's database context derives from `OutboxDbContext`, which holds the outbox, and `AddDatabaseOutbox` registers the rest.
- Save asynchronously. A synchronous save throws.
- A row holds the event's class name, its values as JSON, and the span it was saved in, from which publishing it carries on the trace.
- The publisher builds the event from the row with today's class. A row that no longer fits it, because the class was renamed or lost a property, is refused as a failed attempt, so that no handler is given an event with something missing.
- The program that publishes the events also removes them, 7 days after each was published. One that was given up stays.
