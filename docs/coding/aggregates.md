# Aggregates

An aggregate is a small group of objects that belong together, such as an order and its lines. In Videomatic, a `Video` and its `Job`s are one: the `Video` is the online video kept, and each `Job` is a piece of work on it, such as fetching its details or downloading its audio.

What makes it an aggregate is the boundary drawn around the group: what must be saved together, and changed through one door. The aggregate's own class is that door.

- It is saved and loaded as one: never half of it.
- It is changed only through its own class. Nothing outside reaches in to change a part.
- Others refer to it by its ID, never by holding the object.
- When it has a lifecycle, it is a state machine: one state field, methods that move it, and an event for each move.
- Aggregates affect each other only through events and the handlers that hear them.
- When a flow must wait on the outcomes of several aggregates and react to them, a process manager follows them. It is a small state machine too.

Not every aggregate is a state machine. Guarding its fields does not make a class an aggregate either, as every class does that; only the boundary does.

## Three shapes

| Shape | Example | What it holds |
|---|---|---|
| Plain | `Hook` (planned) | Its own fields only. |
| Refers to others by ID | `Playlist` (planned) | Its own fields, and the typed IDs of the aggregates it lists. |
| Owns entities | `Video` | Its own fields, and its [child entities](entities.md), the `Job`s. |

A plain aggregate, such as a `Hook`, is a page the person writes in the Vault. It has no lifecycle, so it is not a state machine, but it still checks what it is given and is saved through its own repository.

An aggregate that refers to others holds only their [typed IDs](typed-ids.md), never the objects. A `Playlist` lists `VideoId`s; loading a `Video` is a handler's job.

An aggregate that owns entities creates, changes and removes them itself. A `Job` means nothing without its `Video`, is always loaded with it and a `Video` has few, so the `Job`s live inside it. Something that fails any of those tests is an aggregate of its own.

## A state machine

`Video` has a lifecycle, so it is a state machine. Trimmed:

```csharp
public sealed class Video : Entity<VideoId>, IAggregateRoot
{
    public ProviderVideoId ProviderVideoId { get; private set; } = null!;

    public VideoState State { get; private set; }

    public NoteLocation? NoteLocation { get; private set; }

    private readonly List<Job> _jobs = [];

    public IReadOnlyList<Job> Jobs => _jobs.AsReadOnly();

    /// <exception cref="DomainException">The Provider's ID is missing.</exception>
    public static Video Create(ProviderVideoId providerVideoId, TimeProvider timeProvider)
    {
        if (providerVideoId is null)
        {
            throw new DomainException("A Video cannot be created without the Provider's ID, and none was given.");
        }

        var video = new Video
        {
            ProviderVideoId = providerVideoId,
            State = VideoState.Submitted,
        };
        video.AddImportJobs(timeProvider.GetUtcNow());
        video.RegisterDomainEvent(() => new VideoCreatedEvent(video.Id, video.ProviderVideoId));
        return video;
    }

    /// <exception cref="DomainException">The location is missing, or the details Job is not Running.</exception>
    public void DetailsFetched(NoteLocation noteLocation, TimeProvider timeProvider)
    {
        if (noteLocation is null)
        {
            throw new DomainException("DetailsFetched requires the location of the Video note, and none was given.");
        }

        var now = timeProvider.GetUtcNow();
        var details = GetJob(JobKind.Details);
        details.MustBeRunning();
        ChangeState(VideoState.DetailsFetched);
        NoteLocation = noteLocation;
        details.Succeeded(now);
        GetJob(JobKind.Download).ScheduleNext(now);
        RegisterDomainEvent(new VideoDetailsFetchedEvent(Id, ProviderVideoId));
    }

    // Each state, and the states it can be entered from. Only ChangeState reads it.
    private static readonly IReadOnlyDictionary<VideoState, IReadOnlyList<VideoState>> AllowedFrom =
        new Dictionary<VideoState, IReadOnlyList<VideoState>>
        {
            [VideoState.DetailsFetched] = [VideoState.Submitted],
            [VideoState.AudioDownloaded] = [VideoState.DetailsFetched],
            // …
        };

    private void ChangeState(VideoState target)
    {
        if (!AllowedFrom[target].Contains(State))
        {
            throw new DomainException($"A Video cannot go from {State} to {target}.");
        }

        State = target;
    }

    private Job GetJob(JobKind kind) => _jobs.SingleOrDefault(job => job.Kind == kind)
        ?? throw new DomainException($"The Video has no {kind} Job, which is the one given.");

    // Required by Entity Framework.
    private Video()
    {
    }
}
```

`DetailsFetched` is called by the handler that fetched the details, once they are in the Video note. The details `Job` must be Running, as the change is the result of its attempt. It succeeds, and the download `Job`, which has been waiting since the `Video` was created, is scheduled to start now.

The Import is this state machine, not an aggregate of its own: Submitted, DetailsFetched, AudioDownloaded, then Ready or Failed.

### Changing state

- A static read-only dictionary, declared just above the private guard that alone reads it, lists for each state the states it can be entered from.
- Methods are named in the past tense, after the event they raise: `DetailsFetched`, not `FetchDetails`.
- Each method, in this order:
  1. checks its arguments,
  2. checks through one private guard that the change is allowed, even when the state stays the same,
  3. sets the fields, and changes its child entities,
  4. raises its [domain event](domain-events.md) with `RegisterDomainEvent`.
- A change that is not allowed throws a `DomainException`. It never does nothing quietly. Asking for what is already done, such as submitting a `Video` that is Ready, is the [command](commands.md)'s to answer: its handler checks first and returns a result.
- A method that changes no state checks the state it needs.
- `Create` and every change raise an event. The only changes without one are those that come every few seconds and that no one reacts to, such as a `Job`'s progress or the renewal of its lease. A new one is agreed in its issue before it is written.
- A method that needs the time takes a `TimeProvider`, which is required, and reads it once.

## Between aggregates

- One command changes one aggregate. The event it raises is handled, and the handler changes the next one.
- An aggregate never takes or calls a service, and never loads another aggregate. A handler calls the service, or loads the other aggregate, and passes in the result: the details handler asks `IVideoProvider` for the details, writes the Video note, then calls `video.DetailsFetched(location, timeProvider)`.

### Process managers

A flow that must wait on the outcomes of several aggregates is followed by a process manager: a small state machine that hears their events and decides when the flow is done.

Deleting a `Playlist` together with its folder must wait until all its `Video`s are Deleted. The `Playlist` can be its own process manager, with a `Deleting` state:

1. A command moves the `Playlist` to `Deleting`, which raises `PlaylistDeletingEvent`.
2. Its handler loads each of its `Video`s and calls `Deleting` on it, then saves them all at once. It sends no command.
3. A handler of `VideoDeletedEvent` tells the `Playlist` that one of its `Video`s is gone.
4. When none is left, the `Playlist` moves to `Deleted`, and its handler removes the folder.

Most flows need none. Syncing a `Playlist`, and the Vault check, act on each `Video` alone.

## Shape

- Inherits `Entity<TId>` with a [typed ID](typed-ids.md), and implements `IAggregateRoot`.
- One constructor, private, that takes nothing. It goes at the end of the class, with a one-line comment that Entity Framework requires it.
- A static `Create` factory makes a new one.
- Setters are private. A collection is exposed as `IReadOnlyList<T>` over a private field.
- Refers to other aggregates by typed ID only.
- Owns child [entities](entities.md) only when they pass the tests above.
- Reaches no database, no file and no service.
- Has no validator. It checks its own input.
- Has a repository, which serves handlers and lives outside `Domain`. An aggregate kept in the database uses `IRepository<T>`; one kept elsewhere, such as a `Hook` in the Vault, gets a repository of its own in its words, such as `IHookRepository`.
