# Domain events

> **Draft.** Still being reworked. Follow it until a better version replaces it.

A domain event is a fact: something an [aggregate](../aggregates.md) did, for the rest of the app to react to.

```csharp
/// <summary>A Video's details are in its Video note.</summary>
public sealed record VideoDetailsFetchedEvent(VideoId VideoId, ProviderVideoId ProviderVideoId) : IDomainEvent;
```

- It reports what has **already happened**, in the past tense. It is not an instruction: a command is one, in the imperative, such as `DeleteVideo`, and an event reports the result, such as `VideoDeletingEvent`.
- Only the aggregate raises it, in the same method that changes its state.
- It is **saved** with that change, and **published** afterwards, to every [handler](domain-event-handlers.md) of it.
- Handlers react in their own time. The aggregate neither knows them nor waits for them.

This is how aggregates affect each other: `Video` files `VideoDetailsFetchedEvent`, and a handler of it starts the download. Nothing calls the next step.

## Naming

An event is named for the change, ending in `Event`. The method that raises it is named for the same change, without the aggregate:

| Method | Event |
|---|---|
| `Create` | `VideoCreatedEvent` |
| `DetailsFetched` | `VideoDetailsFetchedEvent` |
| `Deleting` | `VideoDeletingEvent` |
| `JobAttemptFailed` | `JobAttemptFailedEvent` |

- Past tense, or a state it moved into, such as `VideoDeletingEvent`: a Delete is under way.
- A fact, never an order: `VideoDeletingEvent`, not `DeleteVideoEvent`.
- One for each change. No catch-all such as `VideoUpdatedEvent`.
- A child [entity](../entities.md) raises none, so `JobAttemptFailedEvent` is the `Video`'s, and carries the `JobId`.

## What it holds

- IDs, plus only what a handler needs **as it was at that moment**. The aggregate may have changed again by the time the event is read.
- Every `Video` event carries the `ProviderVideoId` with the `VideoId`, so that a handler can tag its span without loading the `Video`. See [telemetry](telemetry.md).
- [Value objects](value-objects.md) and [typed IDs](typed-ids.md) are fine. An entity, an aggregate or a connection never is: an event is saved, and holds nothing it does not need.
- No methods.

## When it is raised

Every change raises one: `Create`, each move of state, each change to a child. See [changing state](../aggregates.md#changing-state). The only changes without one are those that come every few seconds and that no one reacts to, such as a `Job`'s progress.

- An event with no handler yet is still filed. A fact nobody hears today is one a later handler or [integration event](integration-events.md) may need.
- One change files one event. When a `Job`'s last attempt fails, `JobAttemptFailed` files `JobGaveUpEvent` instead of `JobAttemptFailedEvent`, not both.
- A handler never raises or publishes one. The aggregates it changes do.

## Created and deleted

An event is registered in one of two ways:

```csharp
// Made now, holding the values as they are at this moment. This is the way for every event but one.
RegisterDomainEvent(new VideoDetailsFetchedEvent(Id, ProviderVideoId));

// Made at the save. Only for Create.
video.RegisterDomainEvent(() => new VideoCreatedEvent(video.Id, video.ProviderVideoId));
```

A new aggregate has no ID until its first save, so `Create` cannot make its event yet. It hands over a recipe, and the event is made right after the save, when the ID exists.

- Only `Create` does this, and only its `CreatedEvent`. A change that happens again later has an event of its own.
- Any other event is made now. One made at the save would read every value as it is by then, and the aggregate may have changed again in between.

A deleted aggregate is gone, so the event that says so carries what the handlers after it can no longer load:

```csharp
/// <summary>A Video's Delete has finished. It says where its note was, which a new submission would forget.</summary>
public sealed record VideoDeletedEvent(VideoId VideoId, ProviderVideoId ProviderVideoId, NoteLocation? NoteLocation)
    : IDomainEvent;
```

## Saved, then published

- The change and its events are saved in **one transaction**. Either both are kept or neither. See [persistence](persistence.md#events).
- Each event is published after the save, to its handlers, **at least once**.
- An event is **raised once** by its aggregate, but it can be **delivered more than once**: the publisher may hand it out again, for instance after a crash before it was marked published. So every handler must be [safe to run twice](domain-event-handlers.md#safe-to-run-twice), `CreatedEvent` and `DeletedEvent` handlers too. A handler of `VideoDeletedEvent` may even run when the `Video` is already gone.
- `CreatedEvent` and `DeletedEvent` differ only in how they are made, for two reasons of their own: a new aggregate has no ID before its save, and a deleted one has nothing left to load.

## Shape

- A sealed record that implements `IDomainEvent`, in the aggregate's `Events/` folder.
- An XML comment that says what happened.
- A record whose values are declared in its one-line header, as above. A [value object](value-objects.md) is written out in full so that its constructor can check its values. An event checks nothing, so it needs no constructor of its own.
- Raised only by its aggregate, with `RegisterDomainEvent`.
