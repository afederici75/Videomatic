# Domain event handlers

A handler **reacts** to one [domain event](domain-events.md): something has happened, and the app must now do something about it. It is how one [aggregate](aggregates.md) affects another, and how the app does work on its own, such as fetching a `Video`'s details.

In Videomatic, a `Job` that has given up raises `JobGaveUpEvent`, and a handler fails its `Video`:

```csharp
internal sealed class FailVideoHandler(IRepository<Video> videos, IVault vault, ILogger<FailVideoHandler> logger)
    : IDomainEventHandler<JobGaveUpEvent>
{
    public async Task Handle(JobGaveUpEvent domainEvent, CancellationToken cancellationToken)
    {
        var video = await videos.GetByIdAsync(domainEvent.VideoId, cancellationToken);
        if (video is null || video.State is VideoState.Failed or VideoState.Deleting)
        {
            logger.LogNothingToFail(domainEvent.VideoId);
            return;
        }

        await vault.RemoveNoteAsync(video.NoteLocation, cancellationToken);
        video.Failed();
        await videos.UpdateAsync(video, cancellationToken);
    }
}
```

Trimmed: the real handler keeps its dependencies in guarded fields.

It follows the same steps each time:

1. Load the aggregate. If it is gone, or no longer needs this, log it and **return normally**.
2. Do the work, through a service if it reaches outside.
3. Ask the aggregate to change, by one of its methods.
4. Save it.

For the path an event takes and what happens when something fails, see [how an event travels](events-and-lanes.md). The handlers and lanes below run in the `Worker`. Today the network lane and `FetchDetailsHandler` exist, and the quick lane; the graphics lane comes with transcription.

## Shape

- An `internal sealed` class that implements `IDomainEventHandler<TEvent>`. The mediator finds internal handlers by itself, and tests reach them through what is public, such as by sending a command and waiting for its events. Nothing needs `InternalsVisibleTo`, which [we never use](general.md#c).
- Named for what it does, ending in `Handler`, so that two handlers of one event can differ.
- In `Application/<feature>/EventHandlers/`, under the feature whose event it handles.
- Does **one thing**.

## What it may do

- Works through aggregates, repositories and services.
- Is not a service itself: nothing calls it through an interface, as the mediator runs it.
- **Never sends a command.** Commands come only from outside, through the API and the command line. A service it calls must not just forward to a command in the same app.
- Never raises or publishes a domain event itself. The aggregates it changes do.
- Runs after the command's changes are saved, in a transaction of its own, so it cannot keep two aggregates in step at once. For that, see [commands](commands.md#more-than-one-aggregate).
- Saves what it changed through the repository, each time the change must be kept before going on, such as a claim before the work starts.
- Adds the IDs it is about to its span, as soon as it knows them. See [telemetry](telemetry.md).

## Lanes

Handlers run in the `Worker` process, which reads saved events in three lanes. Each lane takes its own event types at its own pace, so a Delete never waits behind an Import.

| Lane | Events | What for |
|---|---|---|
| Quick | `VideoDeletingEvent`, `JobGaveUpEvent`, integration events, anything of milliseconds | Delete, fail |
| Network | `VideoImportStartedEvent`, `VideoDetailsFetchedEvent` | details, download |
| Graphics | `AudioDownloadedEvent`, Hook runs | transcription, Hooks |

- An event type belongs to **exactly one lane**, or it would be handled twice. So the quick lane takes **every event type that no slow lane names**: a new event is quick unless a slow lane is given its type.
- In a quick lane a handler's saves and the mark that its event is published are kept together or not at all. In a slow lane each save is kept at once, as a claim must be before the work starts, and the event is marked once its handler has returned.
- The lane is chosen in the `Worker`'s set-up, by event type. A handler does not say which lane it runs in.

### How a lane reads

A lane takes the next event of its own types that is due, one at a time, and hands it to its handlers:

```csharp
await foreach (var item in queue.ReadAsync(lane.EventTypes, stoppingToken))
{
    await RunWithLeaseAsync(item, stoppingToken);
}
```

- The saved events are the queue. The lane's query takes the oldest due row of its types and **claims** it, with `FOR UPDATE SKIP LOCKED`, so two readers never take one row.
- It reads again at **startup**, on **reconnecting**, after **each event**, when told that something was saved, and when the **earliest due time** arrives. It has no fixed interval.
- The tell is PostgreSQL's `LISTEN/NOTIFY`, and it is only a **wake-up**: a `NOTIFY` sent while the `Worker` was down is lost. The table is the record, so a `Worker` that was down for hours carries on from it as if it had never stopped.
- A claimed row whose lease has run out, because the `Worker` died, is claimed again.
- It reads the next event only when the last has been handled, so one event at a time in each lane comes with it.

## A slow step

Some handlers are slow: fetching details from YouTube, downloading audio, transcribing it. They are ordinary handlers too, in a lane of their own so that they hold up nothing else. **The handler does the step; the lane looks after the `Job` around it.**

A new `Video` needs its details:

```csharp
internal sealed class FetchDetailsHandler(
    IRepository<Video> videos, IVideoProvider provider, IVault vault, TimeProvider timeProvider,
    ILogger<FetchDetailsHandler> logger)
    : IDomainEventHandler<VideoImportStartedEvent>
{
    public async Task Handle(VideoImportStartedEvent domainEvent, CancellationToken cancellationToken)
    {
        var video = await videos.GetByIdAsync(domainEvent.VideoId, cancellationToken);
        if (video is not { State: VideoState.Submitted })
        {
            // Deleted, Deleting, or its details already fetched by an earlier run.
            logger.LogDetailsNotNeeded(domainEvent.VideoId);
            return;
        }

        // Saved before any work starts.
        video.JobClaimed(JobKind.Details, timeProvider);
        await videos.UpdateAsync(video, cancellationToken);

        var details = await provider.FetchDetailsAsync(video.ProviderVideoId, cancellationToken);
        if (!details.IsSuccess)
        {
            await AttemptFailedAsync(video, details.RefusalMessage(), cancellationToken);
            return;
        }

        var note = await vault.CreateNoteAsync(video.ProviderVideoId, details.Value, cancellationToken);
        if (!note.IsSuccess)
        {
            await AttemptFailedAsync(video, note.RefusalMessage(), cancellationToken);
            return;
        }

        video.DetailsFetched(note.Value, timeProvider);
        await videos.UpdateAsync(video, cancellationToken);
    }

    private async Task AttemptFailedAsync(Video video, string error, CancellationToken cancellationToken)
    {
        video.JobAttemptFailed(JobKind.Details, error, timeProvider);
        await videos.UpdateAsync(video, cancellationToken);
    }
}
```

The handler:

1. loads the `Video`, and ends quietly if it is gone or its state calls for another step,
2. claims the `Job` and saves, before any work starts,
3. does the work, passing the `CancellationToken` through every call,
4. on success, calls the change the work brings, which raises the event for the next step,
5. on failure, which comes back as a result, records the attempt with `JobAttemptFailed` and returns normally. The `Job` waits for its next attempt, or gives up if that was the last.

The lane, while the handler runs:

- renews the **lease** of the `Video`'s Running `Job` every 20 seconds. If the `Job` is no longer Running, because a Delete stopped it, the lane cancels the handler's token, as Ctrl+C does.
- on shutdown, cancels the token and hands the attempt back with `JobReleased`, so it uses no attempt.

and after it:

- if the `Job` is Waiting for another attempt, hands the same event out again at the `Job`'s next start. The `Job` alone counts the attempts and spaces them.

A handler run again after a crash finds its `Job` Running. If the lease has not run out, the handler returns at once, and the lane hands the event out again when it does, so the event never goes Dead for it. If the lease has run out on the last attempt, the handler gives the `Job` up.

A step stopped by a Delete ends there, not Failed, and removes what it wrote. A `Job` that gave up raises `JobGaveUpEvent`, and the quick lane fails the `Video`.

## Safe to run twice

An event is raised once, but can be delivered more than once. So **every handler must be safe to run twice**.

1. Assume any event can arrive twice.
2. Check the state before acting. If the work is done, log it and return normally.
3. Where two runs could both pass the check, a unique database key, or the aggregate's concurrency token, such as a `Video`'s state, stops the second. See [persistence](persistence.md#changes-saved-meanwhile).
4. Work outside the database, such as on files or other services, must be safe to repeat. A Video note is written under a temporary name, then renamed.

## When the work cannot be done

- An aggregate that is not found has been deleted: the handler logs it and returns normally.
- A slow step's failure is an attempt its `Job` records, as above.
- A quick handler that cannot do its work yet lets the exception rise, and the publisher tries the event again within 5 seconds, 3 times at most. See [failures](failures.md#in-event-handlers).
