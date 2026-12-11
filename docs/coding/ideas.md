# Ideas and tips

Things settled in talks about the guides that no single guide owns: designs to build when their time comes, and tips that explain a rule. A design here is **not built until a slice needs it**, as [`CLAUDE.md`](../../CLAUDE.md) asks.

## Work on other aggregates: a shared `Job`

Today a `Job` is work on a `Video`. A `Playlist` will need its own, such as syncing. Do not copy the class, and do not make `Job` an aggregate of its own, since a `Video`'s rules need its `Job`s saved in the same step.

Share the behaviour with a base class, one table for each owner:

```csharp
public abstract class Job : Entity<JobId>     // state machine, attempts, retries, lease
public sealed class VideoJob : Job            // Details, Download, Transcription, Delete
public sealed class PlaylistJob : Job         // Sync, …
```

- A base class shares *behaviour*. An interface would share only a shape, and each class would copy the code.
- Named `Job`, not `JobBase`: .NET naming guidance avoids the `Base` suffix.
- A `VideoJob` still means nothing without its `Video`, and a `PlaylistJob` without its `Playlist`. They share code, not rows.
- The base class is not mapped as a table of its own. Each owner's job type has its table, with a foreign key to the owner.
- When it happens, [aggregates](aggregates.md) changes only in the class name used in its examples.
- Not built until a second aggregate has jobs. Until then we would be guessing what they share.

## The clock is read once

A child [entity](entities.md)'s method takes a `DateTimeOffset`, and its aggregate's method takes a `TimeProvider`. `TimeProvider` would work in an entity too. The point is to read the clock **once** per change: if an aggregate and each of its children read it, one change gets several slightly different times.

## A table is not a repository

A child entity has a table of its own, with a foreign key to its aggregate's, and is not kept as JSON. That gives it no repository: `IRepository<T>` and `IReadRepository<T>` accept only aggregates, so `IRepository<Job>` does not compile. That is deliberate. Everything goes through the aggregate's repository, so nothing can change a `Job` behind its `Video`'s back. To find a `Video` by its `Job`s, use a [specification](drafts/specifications.md) on the `Video`.

## Which rules are standard DDD

When a guide's rule is questioned, this says how common it is:

| Rule | Standing |
|---|---|
| An entity has an identity | Core: it is what makes it an entity |
| A child entity is saved and loaded with its aggregate | Core |
| Only the aggregate changes its children; others may read them | Core: all changes go through the root |
| An object guards its own fields and state | Widely recommended: a rich model, not bags of setters |
| Only the aggregate raises events, not its children | A common convention, not a core rule |
| One command changes one aggregate; events carry the rest | Common practice, and the safe way to keep a save small |
