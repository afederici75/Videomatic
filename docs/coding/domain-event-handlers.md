# Domain event handlers

A handler reacts to one [domain event](domain-events.md). Most take milliseconds. Some are slow steps, such as fetching a `Video`'s details from YouTube or transcribing its audio: they are ordinary handlers too, run in a lane of their own so that they hold up nothing else.

A quick one fails a `Video` whose `Job` gave up. As [ADR 0004](../adr/0004-deletes-finish-by-themselves.md) asks, its note is removed before it is marked Failed:

```csharp
internal sealed class FailVideoHandler(
    IRepository<Video> videos, IVault vault, TimeProvider timeProvider, ILogger<FailVideoHandler> logger)
    : IDomainEventHandler<JobGaveUpEvent>
{
    private readonly IRepository<Video> _videos = videos ?? throw new ArgumentNullException(nameof(videos));
    private readonly IVault _vault = vault ?? throw new ArgumentNullException(nameof(vault));
    private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    private readonly ILogger<FailVideoHandler> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public async Task Handle(JobGaveUpEvent domainEvent, CancellationToken cancellationToken)
    {
        var video = await _videos.GetByIdAsync(domainEvent.VideoId, cancellationToken);
        if (video is null || video.State is VideoState.Failed or VideoState.Deleting)
        {
            _logger.LogNothingToFail(domainEvent.VideoId);
            return;
        }

        await _vault.RemoveNoteAsync(video.NoteLocation, cancellationToken);
        video.Failed();
        await _videos.UpdateAsync(video, cancellationToken);
    }
}
```

## Shape

- An `internal sealed` class that implements `IDomainEventHandler<TEvent>`.
- Named for what it does, ending in `Handler`, so that two handlers of one event can differ.
- In `Application/<aggregate>/EventHandlers/`, under the aggregate that raised the event.
- Does one thing.

## What it may do

- Works through aggregates, repositories and services.
- Is not a service itself: nothing calls it through an interface, as the mediator runs it.
- Never sends a command. Commands come only from outside, through the API and the command line. A service it calls must not just forward to a command in the same app.
- Never raises or publishes a domain event itself. The aggregates it changes do.
- Runs after the command's changes are saved, in a transaction of its own, so it cannot keep two aggregates in step at once. For that, see [commands](commands.md).

## Lanes

Handlers run in the `Worker` process, which reads saved events in three lanes. Each lane takes its own event types at its own pace, so a Delete never waits behind an Import.

| Lane | Events | What for |
|---|---|---|
| Quick | `VideoDeletingEvent`, `JobGaveUpEvent`, integration events, anything of milliseconds | Delete, fail |
| Network | `VideoCreatedEvent`, `VideoDetailsFetchedEvent` | details, download |
| Graphics | `AudioDownloadedEvent`, Hook runs | transcription, Hooks |

- An event type belongs to exactly one lane, or it would be handled twice.
- The lane is chosen in the `Worker`'s set-up, by event type. A handler does not say which lane it runs in.

## A slow step

A slow step does its work through the `Job` of its `Video`, which records the claim, the attempts, the progress and the last error. The handler:

1. loads the `Video`, and ends quietly if it is gone or its state calls for another `Job`,
2. claims the `Job` and saves, before any work starts,
3. holds the `Job`'s lease while it works,
4. on success, calls the change the work brings, which raises the event for the next step,
5. on failure, records the attempt on the `Job`, and throws `RetryLaterException` if the `Job` has attempts left.

```csharp
public async Task Handle(VideoCreatedEvent domainEvent, CancellationToken cancellationToken)
{
    var video = await _videos.GetByIdAsync(domainEvent.VideoId, cancellationToken);
    if (video?.State != Video.StateCallingFor(JobKind.Details))
    {
        _logger.LogDetailsNotNeeded(domainEvent.VideoId);
        return;
    }

    video.JobClaimed(JobKind.Details, _timeProvider);
    await _videos.UpdateAsync(video, cancellationToken);
    await using var lease = _leases.Hold(video.Id, JobKind.Details, cancellationToken);

    var written = await FetchAndWriteNoteAsync(video.ProviderVideoId, lease.Token);
    if (written.IsSuccess)
    {
        video.DetailsFetched(written.Value, _timeProvider);
    }
    else if (written.IsInvalid())
    {
        // Such as a live video: no other attempt would do better.
        video.JobGaveUp(JobKind.Details, written.RefusalMessage(), _timeProvider);
    }
    else
    {
        video.JobAttemptFailed(JobKind.Details, written.RefusalMessage(), _timeProvider);
    }

    await _videos.UpdateAsync(video, cancellationToken);
    if (video.Jobs.Single(job => job.Kind == JobKind.Details) is { State: JobState.Waiting } details)
    {
        throw new RetryLaterException(details.EarliestStart);
    }
}
```

- An expected failure, such as YouTube not answering, comes back as a result, as everywhere else. An exception is a mistake, and is answered as one, under [when the work cannot be done](#when-the-work-cannot-be-done).
- `RetryLaterException` makes the lane hand the same event out again at the `Job`'s next start. The `Job` alone counts the attempts and spaces them; the lane only knows events and when each is due.
- A `Job` that gave up raises `JobGaveUpEvent`, and the quick lane fails the `Video`.

### Stopping

- While the work runs, the lease is renewed every 20 seconds. Renewing loads the `Video`; if the `Job` is no longer Running, because a Delete stopped it, the lease cancels its token, as Ctrl+C does.
- A step stopped by a Delete ends quietly, not Failed, and removes what it wrote. So does one that finds its `Video` Deleting, or gone.
- A step cut short because the `Worker` is shutting down hands its attempt back with `JobReleased`, and the event is handed out again at the next start. It uses no attempt.

## Logging

- A handler that does real work logs its own decisions, such as that there was nothing to do, through [source-generated methods](general.md#c).
- It does so inside the span the publisher already starts for each event, `Publish {Type}`, which carries on the command's trace. A handler adds the IDs the span is about, as soon as it knows them, such as `Activity.Current.TagVideo(video)`.
- No handler exists only to log an event.

## Safe to run twice

1. Assume any event can arrive twice.
2. Check the state before acting. If the work is done, log it and return normally.
3. Where two runs could both pass the check, a unique database key, or the aggregate's concurrency token, such as a `Video`'s state, stops the second.
4. Work outside the database, such as on files or other services, must be safe to repeat. A Video note is written under a temporary name, then renamed.

## When the work cannot be done

A quick handler throws an `AppException`, our own exception in the `Application` project, when the work cannot be done yet, such as the Vault being out of reach for a moment. The event is then published again within 5 seconds. After 3 failed attempts it is given up, so this is only for what passes quickly.

```csharp
if (!await _vault.IsReachableAsync(cancellationToken))
{
    throw new AppException("The Vault cannot be reached.");
}
```

An aggregate that is not found has been deleted, and its events need nothing more: the handler logs it and returns normally.

A slow step does not throw `AppException`: its `Job` counts its attempts, and it throws `RetryLaterException`.
