# Domain event handlers

A handler reacts to one [domain event](domain-events.md). Most take milliseconds. Some are slow steps, such as fetching a `Video`'s details from YouTube or transcribing its audio: they are ordinary handlers too, run in a lane of their own so that they hold up nothing else.

A new `Video` needs its details. This handler fetches them and writes the Video note:

```csharp
internal sealed class FetchDetailsHandler(
    IRepository<Video> videos,
    IVideoDetailsFetcher fetcher,
    IVault vault,
    TimeProvider timeProvider,
    ILogger<FetchDetailsHandler> logger)
    : IDomainEventHandler<VideoCreatedEvent>
{
    private readonly IRepository<Video> _videos = videos ?? throw new ArgumentNullException(nameof(videos));
    private readonly IVideoDetailsFetcher _fetcher = fetcher ?? throw new ArgumentNullException(nameof(fetcher));
    private readonly IVault _vault = vault ?? throw new ArgumentNullException(nameof(vault));
    private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    private readonly ILogger<FetchDetailsHandler> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public async Task Handle(VideoCreatedEvent domainEvent, CancellationToken cancellationToken)
    {
        var video = await _videos.GetByIdAsync(domainEvent.VideoId, cancellationToken);
        if (video is not { State: VideoState.Submitted })
        {
            // Deleted, Deleting, or its details already fetched by an earlier run.
            _logger.LogDetailsNotNeeded(domainEvent.VideoId);
            return;
        }

        // Saved before any work starts.
        video.JobClaimed(JobKind.Details, _timeProvider);
        await _videos.UpdateAsync(video, cancellationToken);

        var details = await _fetcher.FetchAsync(video.ProviderVideoId, cancellationToken);
        if (!details.IsSuccess)
        {
            await AttemptFailedAsync(video, details.RefusalMessage(), cancellationToken);
            return;
        }

        var note = await _vault.CreateNoteAsync(video.ProviderVideoId, details.Value, cancellationToken);
        if (!note.IsSuccess)
        {
            await AttemptFailedAsync(video, note.RefusalMessage(), cancellationToken);
            return;
        }

        video.DetailsFetched(note.Value, _timeProvider);
        await _videos.UpdateAsync(video, cancellationToken);
    }

    private async Task AttemptFailedAsync(Video video, string error, CancellationToken cancellationToken)
    {
        video.JobAttemptFailed(JobKind.Details, error, _timeProvider);
        await _videos.UpdateAsync(video, cancellationToken);
    }
}
```

## Shape

- An `internal sealed` class that implements `IDomainEventHandler<TEvent>`. The mediator finds internal handlers by itself, and tests reach them through what is public, such as by sending a command and waiting for its events. Nothing needs `InternalsVisibleTo`, which [we never use](general.md#c).
- Named for what it does, ending in `Handler`, so that two handlers of one event can differ.
- In `Application/<feature>/EventHandlers/`, under the feature whose event it handles, such as `Application/Videos/EventHandlers/`.
- Does one thing.

## What it may do

- Works through aggregates, repositories and services.
- Is not a service itself: nothing calls it through an interface, as the mediator runs it.
- Never sends a command. Commands come only from outside, through the API and the command line. A service it calls must not just forward to a command in the same app.
- Never raises or publishes a domain event itself. The aggregates it changes do.
- Runs after the command's changes are saved, in a transaction of its own, so it cannot keep two aggregates in step at once. For that, see [commands](commands.md).
- Saves what it changed through the repository, each time the change must be kept before going on, such as a claim before the work starts.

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

The handler does the step; the lane looks after the `Job` around it.

The handler:

1. loads the `Video`, and ends quietly if it is gone or its state calls for another step,
2. claims the `Job` and saves, before any work starts,
3. does the work, passing the `CancellationToken` through every call,
4. on success, calls the change the work brings, which raises the event for the next step,
5. on failure, which comes back as a result, records the attempt with `JobAttemptFailed` and returns normally. The `Job` waits for its next attempt, or gives up if that was the last.

The lane, while the handler runs:

- renews the lease of the `Video`'s Running `Job` every 20 seconds. If the `Job` is no longer Running, because a Delete stopped it, the lane cancels the handler's token, as Ctrl+C does.
- on shutdown, cancels the token and hands the attempt back with `JobReleased`, so it uses no attempt.

and after it:

- if the `Job` is Waiting for another attempt, hands the same event out again at the `Job`'s next start. The `Job` alone counts the attempts and spaces them.

A step stopped by a Delete ends there, not Failed, and removes what it wrote. A `Job` that gave up raises `JobGaveUpEvent`, and the quick lane fails the `Video`.

## A quick handler

Failing a `Video` whose `Job` gave up takes a moment. As [ADR 0004](../adr/0004-deletes-finish-by-themselves.md) asks, its note is removed before it is marked Failed:

```csharp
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
```

## Logging

- A handler that does real work logs its own decisions, such as that there was nothing to do, through source-generated methods.
- It does so inside the span the publisher already starts for each event, `Publish {Type}`, which carries on the command's trace. A handler adds the IDs the span is about, as soon as it knows them, such as `Activity.Current.TagVideo(video)`.
- No handler exists only to log an event.

## Safe to run twice

1. Assume any event can arrive twice.
2. Check the state before acting. If the work is done, log it and return normally.
3. Where two runs could both pass the check, a unique database key, or the aggregate's concurrency token, such as a `Video`'s state, stops the second.
4. Work outside the database, such as on files or other services, must be safe to repeat. A Video note is written under a temporary name, then renamed.

## When the work cannot be done

- An aggregate that is not found has been deleted, and its events need nothing more: the handler logs it and returns normally.
- A slow step's failure is an attempt its `Job` records, as above.
- A quick handler throws an `AppException`, our own exception in the `Application` project, when the work cannot be done yet, such as the Vault being out of reach for a moment. The event is then published again within 5 seconds. After 3 failed attempts it is given up, so this is only for what passes quickly.
