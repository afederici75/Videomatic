# Entities

An entity is an object with an identity: it stays the same one while its values change, such as an item of an order whose quantity goes from 1 to 3.

In Videomatic, a `Job` is one: a piece of work on a `Video`, such as downloading its audio. It waits, runs, fails and runs again, and is the same `Job` throughout.

A child entity lives **inside** an [aggregate](aggregates.md). The aggregate's class is the door, and the entity is behind it.

- It has an ID of its own.
- It is saved and loaded with its aggregate, never by itself.
- It is changed only by its aggregate. Others may read it.
- It guards its own fields, and its own state when it has a *lifecycle*.
- It raises no events. Its aggregate does.

## Entity, value object or aggregate

| Kind | Example | What tells it apart |
|---|---|---|
| [Value object](drafts/value-objects.md) | `JobProgress` | No identity: two with the same values are the same. It never changes; it is replaced. |
| Child entity | `Job` | An identity, inside one aggregate. |
| [Aggregate](aggregates.md) | `Video` | An identity, and a boundary of its own. |

Make something a child entity only when all three hold:

1. It means nothing without its parent. A `Job` is work on one `Video`.
2. It is always loaded with its parent. What a `Video` may do depends on its `Job`s.
3. There are few. A `Video` has one `Job` of each kind.

Something that fails any of them is an aggregate of its own, referred to by [typed ID](drafts/typed-ids.md). A `Playlist` can list thousands of `Video`s, and a `Video` means something without it.

## A state machine

`Job` has a lifecycle, so it is a state machine, built like [its aggregate's](aggregates.md#a-state-machine). Trimmed:

```csharp
public sealed class Job : Entity<JobId>
{
    public JobKind Kind { get; private set; }

    public JobState State { get; private set; }

    public int Attempts { get; private set; }

    public DateTimeOffset EarliestStart { get; private set; }

    public string? LastError { get; private set; }

    internal static Job Create(JobKind kind, DateTimeOffset now) =>
        new() { Kind = kind, State = JobState.Waiting, EarliestStart = now };

    /// <summary>The Job waits for its next attempt, or gives up if this was the last.</summary>
    internal void AttemptFailed(string error, DateTimeOffset now)
    {
        RequireError(error);
        if (!HasAttemptsLeft)
        {
            GaveUp(error, now);
            return;
        }

        ChangeState(JobState.Waiting);
        EarliestStart = now + RetryDelays[Math.Min(Attempts, RetryDelays.Count) - 1];
        LastError = error;
    }

    // Each state, and the states it can be entered from. Only ChangeState reads it.
    private static readonly IReadOnlyDictionary<JobState, IReadOnlyList<JobState>> AllowedFrom =
        new Dictionary<JobState, IReadOnlyList<JobState>>
        {
            [JobState.Waiting] = [JobState.Running],
            [JobState.Succeeded] = [JobState.Running],
            // …
        };

    private void ChangeState(JobState target)
    {
        if (!AllowedFrom[target].Contains(State))
        {
            throw new DomainException($"A Job cannot go from {State} to {target}.");
        }

        State = target;
    }

    // Required by Entity Framework.
    private Job()
    {
    }
}
```

How many attempts a `Job` gets, and how long it waits between them, are rules about one `Job`, so they live in `Job`. The `Video` does not know them.

### Changing state

As in [aggregates](aggregates.md#changing-state), with three differences:

- `Create` and every method that changes it are `internal`, so only the domain can call them, and only its aggregate does.
- It raises no events.
- A method that needs the time takes a `DateTimeOffset`, not a `TimeProvider`. The aggregate reads the clock once, so everything it changes together has the same time.

## Through the aggregate

A handler never calls a `Job`. It calls the `Video`, saying which `Job` it means:

```csharp
video.JobAttemptFailed(JobKind.Download, error, timeProvider);
```

The `Video` finds the `Job`, lets it change, and raises the event that says what happened:

```csharp
public void JobAttemptFailed(JobKind kind, string error, TimeProvider timeProvider)
{
    var job = GetJob(kind);
    job.AttemptFailed(error, timeProvider.GetUtcNow());
    RegisterDomainEvent(job.State == JobState.Failed
        ? new JobGaveUpEvent(Id, ProviderVideoId, job.Id)
        : new JobAttemptFailedEvent(Id, ProviderVideoId, job.Id));
}
```

Each of the two guards what it knows:

| Rule | Who checks it | Why |
|---|---|---|
| Only a Running `Job` can fail an attempt | `Job` | It is about that `Job` alone. |
| A download cannot be claimed before the details are fetched | `Video` | It needs the state of the `Video`. |

## Adding and removing

The aggregate holds its entities in a private list, and alone adds to it and removes from it:

```csharp
private readonly List<Job> _jobs = [];

public IReadOnlyList<Job> Jobs => _jobs.AsReadOnly();
```

A new `Video` creates its Import `Job`s. A Delete adds one more. When the `Video` is removed, its `Job`s go with it.

## Shape

- Inherits `Entity<TId>` with a [typed ID](drafts/typed-ids.md), and does not implement `IAggregateRoot`.
- One constructor, private, that takes nothing, placed and commented as in [aggregates](aggregates.md#shape).
- A static `internal` `Create` factory makes a new one.
- Setters are private.
- Reaches no database, no file and no service.
- Has no validator. It checks its own input.
- Has a table of its own, with a foreign key to its aggregate's. It is not kept as JSON.
- Has no repository, table or not: `IRepository<T>` takes only aggregates. Saving the `Video` saves its `Job`s, and loading it loads them.
