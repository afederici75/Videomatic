# Persistence

Persistence is how the model is **saved and loaded**. The domain knows nothing of it: a `Video` has no attributes, no table names and no idea it is stored.

Entity Framework stays in `Infrastructure`, and in `SharedKernel.EntityFrameworkCore`, which holds what any app would need. Everything else reaches data through a [repository](#repositories).

In Videomatic, one database holds the `Video`s, their `Job`s and the saved events. A `Video` and its `Job`s are [one aggregate](aggregates.md), and are saved and loaded as one.

## Mapping

Each aggregate and entity has one class that says how it is stored, in `Persistence/Configurations/`. They are found from the assembly, so a new one is one new file. Trimmed:

```csharp
internal sealed class VideoConfiguration : IEntityTypeConfiguration<Video>
{
    public void Configure(EntityTypeBuilder<Video> builder)
    {
        builder.HasKey(video => video.Id);
        builder.Property(video => video.Id).ValueGeneratedOnAdd();
        builder.ComplexProperty(video => video.ProviderVideoId, id =>
        {
            id.Property(x => x.Provider).HasConversion<string>().HasMaxLength(EnumNameLength);
            id.Property(x => x.Value);
        });
        // A save is refused if the state in the database is not the one loaded.
        builder.Property(video => video.State).HasConversion<string>().HasMaxLength(EnumNameLength)
            .IsConcurrencyToken();
        // A Job goes with its Video: loaded with it, and removed once the Video drops it.
        builder.HasMany(video => video.Jobs).WithOne().HasForeignKey(JobConfiguration.VideoIdProperty).IsRequired();
        builder.Navigation(video => video.Jobs).AutoInclude();

        // The database itself refuses to keep one Video twice.
        builder.HasIndex(video => new { video.ProviderVideoId.Provider, video.ProviderVideoId.Value }).IsUnique();
    }
}
```

- [Typed IDs](typed-ids.md) are converted by a **convention** for the whole model. Never convert one property by property. The context names the domain's assembly, and calls its base for the shared kernel's own.
- **The database assigns keys.** `ValueGeneratedOnAdd`.
- A child [entity](entities.md) is included automatically (`AutoInclude`), so that it is always loaded with its aggregate.
- A [value object](value-objects.md) is a *complex property*, with each of its properties named. It is stored in the aggregate's own row.
- An enumeration is saved as its **name**, so that a row reads as text and reordering the enumeration breaks nothing.
- A **unique index** guards whatever must be unique. It is the last word, since a check in code can race.

## Repositories

A handler never sees the database context. It asks for a repository, and gives it a [specification](specifications.md).

- `IRepository<T>` saves and changes. What it loads is **tracked**, which means the context watches it, so that it knows what changed when it saves.
- `IReadRepository<T>` only reads. Nothing it loads is tracked, as watching rows nobody changes costs time and memory.
- So in a command, load what you will change through `IRepository`. A query uses `IReadRepository` only.
- A repository saves as it adds, updates or deletes. A handler never calls `SaveChangesAsync`.
- `UpdateAsync` writes **only what changed** of what the repository loaded, so that saving one value does not put the others back as they were. An aggregate that was not loaded by it is refused.
- A value object that changed in part is written whole, so that no value saved meanwhile is left inside it.
- Saving what may be saved only once throws `DuplicateException`, and detaches the entity so that a later save does not try it again. See [failures](failures.md).

The library tracks by default, so the read repository turns it off in three places:

```csharp
internal sealed class EfReadRepository<T>(VideomaticDbContext database)
    : RepositoryBase<T>(database), IReadRepository<T>
    where T : class, IAggregateRoot
{
    private readonly VideomaticDbContext _database = database ?? throw new ArgumentNullException(nameof(database));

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

## Changes saved meanwhile

Two commands may change one aggregate at once, and the second must not undo the first.

- This is Entity Framework's *optimistic concurrency*: nothing is locked. A `Video` maps its state as a **concurrency token** (`IsConcurrencyToken` above). The save becomes `UPDATE … WHERE Id = @id AND State = @stateLoaded`, and when no row matches, because the state changed since the `Video` was loaded, Entity Framework throws. So work that finishes after a Delete cannot undo it.
- A token is usually a version number or a row stamp that every change bumps. Here the state is the token, since it is what a stale save would wrongly overwrite.
- For such an aggregate, `UpdateAsync` also writes its own row, even when only a child changed. Otherwise the token would not be checked.
- Save a change to one through `UpdateAsync` only, as the other ways of saving do not keep these rules.
- Nothing retries a refused save. It throws `DbUpdateConcurrencyException`, unless a unique index refuses it first.

## Who and when

Every entity records who created it and who last changed it, and when: `CreatedBy`, `CreatedOn`, `UpdatedBy` and `UpdatedOn`. Handlers never write them.

- The base class `Entity<TId>` has them, through `ITrackedEntity`, so every aggregate and child entity does, with nothing to write.
- A save interceptor fills them in, with the user and a `TimeProvider`.
- They raise no events.

## Events

An aggregate and its [domain events](domain-events.md) are saved **in one transaction**, so that neither exists without the other.

- `OutboxDbContext` gives every asynchronous save that transaction, so nothing has to remember to. The interceptor starts none.
- A unit of work, such as the command's, keeps several saves together. A save inside one joins its transaction.
- The shared kernel's `OutboxPublisherInterceptor` runs after each save, which is when a new aggregate's ID is known. The events are forgotten by their entities and written by an `IDomainEventWriter`, as one outbox row each.
- The app's database context derives from `OutboxDbContext`, which holds the outbox, and `AddDatabaseOutbox` registers the rest.
- Save asynchronously. A synchronous save throws.
- A row holds the event's class name, its values as JSON, and the span it was saved in, from which publishing it carries on the trace.
- The publisher builds the event from the row with today's class. A row that no longer fits it, because the class was renamed or lost a property, is refused as a failed attempt, so that no handler is given an event with something missing.
- The program that publishes the events also removes them, 7 days after each was published. One that was given up stays.

## Two stores

Videomatic keeps its facts in **two places**, and they share no transaction:

| Home | The record of |
|---|---|
| The database | The states of the aggregates, the details of each `Video` as fetched, their `Job`s, and the saved events |
| The Vault | The Video notes, the Transcripts and what the person wrote in them, the `Hook`s, and whether a note still exists |

Each fact has **one home**, and the other store follows it. Never ask for a transaction across both: it would be slow and brittle, and nothing here needs it. [Deleting a `Video`](aggregates.md#removing-an-aggregate) is the example: the database says Deleting before anything is removed, and Deleted only afterwards.

- **The app changes the Vault.** The database leads. A change and its event are saved in one transaction, and a [handler](domain-event-handlers.md) writes to the Vault afterwards. It is safe to run again, is run again until it works, and never undoes.
- **The person changes the Vault.** The Vault leads. A periodic check, the Check, finds what is gone, such as a note that was deleted in Obsidian, and the database follows by Deleting that `Video`.
- **An aggregate kept in the Vault**, such as a `Hook`, has no row to keep in step: its only home is the Vault. Its repository is written in the aggregate's own words, such as `IHookRepository` with `List`, `Get`, `Add`, `Save` and `Delete`, and is implemented over the Vault's files. `IRepository<T>` is for what the database holds.

The two stores may disagree for a moment, but they always agree in the end.

