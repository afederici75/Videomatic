# Failures

> **Draft.** Still being reworked. Follow it until a better version replaces it.

Something goes wrong in one of three ways:

| What | How | Example |
|---|---|---|
| An expected failure | returned as a result | The Video is already in the library. |
| A refusal only the database can tell | `DuplicateException`, thrown | The same Video was added meanwhile. |
| A mistake, or something out of reach | thrown, and let rise | A Job claimed while its Video is Deleting; the database is down. |

Submitting a Video meets all three. The handler asks the `Video` what it is before changing it:

```csharp
var video = await _videos.FirstOrDefaultAsync(new VideosSpecification(providerVideoId), cancellationToken);
if (video is not (null or { State: VideoState.Failed }))
{
    // Under way, Ready or Deleting: expected, so returned.
    return Result.Conflict(VideoMessages.AlreadyInLibrary);
}

if (video is null)
{
    video = Video.Create(providerVideoId, _timeProvider);
    // The repository throws a DuplicateException if the same video was added since the check above.
    await _videos.AddAsync(video, cancellationToken);
}
else
{
    // Throws a DomainException only if the check above is wrong.
    video.Submitted(_timeProvider);
    await _videos.UpdateAsync(video, cancellationToken);
}

return Result.Created(SubmitVideoResponse.From(video));
```

## Results

- Commands, queries and services return `Result` or `Result<T>` when they can fail in a way the caller must answer: `NotFound`, `Conflict`, `Invalid`.
- The aggregate never decides that something was asked for nothing. The handler checks its state first and returns the result, as above; the aggregate throws when its rules would break. See [aggregates](../aggregates.md#changing-state).
- A service that reaches outside the app, such as `IVideoDetailsFetcher`, returns why it could not.
- A lookup returns a result, not null. Parsing that can fail is a `TryParse` on the [value object](../value-objects.md).

## Thrown refusals

One refusal is thrown, as nothing can return it: `DuplicateException`. The database's unique key turned away a save, and the repository throws it. A check beforehand returns the result, and the throw covers what changed in between. The API's `RefusalExceptionHandler` answers it with 409; nothing else catches it.

A refused request, a list too, is never thrown: every command and query returns a `Result`, so the validation behavior returns `Result.Invalid` and the handler never runs.

## Mistakes

- A `DomainException` is an aggregate, entity or value object refusing a change that breaks its rules. It means the calling code is wrong.
- Any other exception, such as the database being out of reach, is let rise. Catch only what you can answer.
- A message says what is wrong with what was given: "The Details Job given cannot be claimed while the Video is Deleting.", not "Only a Submitted Video's Job can be claimed."
- A refusal's message never repeats what was sent, as it is recorded.

## Stopping

A cancelled token is not a failure. Code that catches exceptions lets it through with `when (!exception.IsStoppingFor(cancellationToken))`.

## In event handlers

- An aggregate not found was deleted: log it and return.
- A slow step's failure is a result. Record it with `JobAttemptFailed` and return; the `Job` counts the attempts. See [a slow step](domain-event-handlers.md#a-slow-step).
- A quick handler that cannot work yet, such as with the Vault out of reach, lets the exception rise. The publisher tries the event again within 5 seconds, 3 times at most.

## How each shows

| What | Span ([telemetry](telemetry.md)) | API |
|---|---|---|
| A result, or a `DuplicateException` | `outcome` tag, Error status with the message | 400, 404 or 409, with the message |
| A slow step's failed attempt | Error status with the reason | none |
| A mistake | Error status, the exception recorded | 500, with no detail |
| Stopping | nothing | nothing |

A failure is logged once, by what decides what comes next, such as the event publisher. Code that lets an exception rise does not log it.
