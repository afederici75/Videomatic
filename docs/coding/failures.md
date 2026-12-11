# Failures

Something goes wrong in one of **three ways**, and each is handled in its own way:

| Kind | How it travels | Example |
|---|---|---|
| Expected | Returned, as a `Result` | The `Video` is already in the library. |
| Refused by the database | Thrown, as a `DuplicateException` | The same `Video` was added a moment ago by someone else. |
| A mistake, or out of reach | Thrown, and left to rise | A `Job` claimed while its `Video` is being deleted; the database is down. |

The rule behind it: **return what a caller can answer, throw what it cannot.** A person told "already in the library" can act on it. Nobody can act on "the database is down", so it travels up until something that can decide takes it.

## Submitting a video meets all three

```csharp
var providerVideoId = ProviderVideoId.Parse(command.Address);
if (await known.AnyAsync(new VideoByProviderVideoIdSpecification(providerVideoId), cancellationToken))
{
    // Expected, so returned.
    return Result.Conflict(VideoMessages.AlreadyInLibrary);
}

var video = Video.Create(providerVideoId, timeProvider);
// If the same video was added since the check above, the repository throws a DuplicateException.
// If the database is down, any other exception rises.
await videos.AddAsync(video, cancellationToken);
return Result.Created(Response.From(video));
```

The check comes first and returns, so the person gets a plain answer. The throw covers only what changed in between.

## Expected: returned

A [command](commands.md#what-it-returns) or [query](queries.md) returns a `Result` or `Result<T>` when it can fail in a way the caller must answer: `NotFound`, `Conflict`, `Invalid`.

- A refused request is **never thrown**. Every command and query returns a `Result`, so the validation behavior returns `Result.Invalid` and the handler never runs.
- The aggregate never decides that something was asked for nothing. The handler checks its state first and returns the result. The aggregate throws only when its rules would break. See [aggregates](aggregates.md#changing-state).
- A service that reaches outside the app, such as `IVideoDetailsFetcher`, returns why it could not.
- A lookup returns a result, not null. Parsing that can fail is a `TryParse` on the [value object](value-objects.md).

## Refused by the database: `DuplicateException`

One refusal is thrown, because nothing can return it: the database's unique key turned away a save. The repository catches that, detaches the entity so that a later save does not try it again, and throws `DuplicateException`. See [persistence](persistence.md#repositories).

The API's `RefusalExceptionHandler` answers it with 409. Nothing else catches it.

## Mistakes

- A `DomainException` is an aggregate, entity or value object refusing a change that breaks its rules. It means the **calling code is wrong**, and the person did nothing wrong.
- Any other exception, such as the database being out of reach, is let rise. Catch only what you can answer.
- A message says what is wrong with what was given: "The Details Job given cannot be claimed while the Video is Deleting.", not "Only a Submitted Video's Job can be claimed."
- A refusal's message never repeats what was sent, as it is recorded.

## Stopping

A cancelled token is not a failure: the app is shutting down, or the caller left. Code that catches exceptions lets it through:

```csharp
catch (Exception exception) when (!exception.IsStoppingFor(cancellationToken))
```

## In event handlers

- An aggregate not found was deleted: log it and return.
- A slow step's failure is a result. Record it with `JobAttemptFailed` and return; the `Job` counts the attempts. See [a slow step](drafts/domain-event-handlers.md#a-slow-step).
- A quick handler that cannot work yet, such as with the Vault out of reach, lets the exception rise. The publisher tries the event again within 5 seconds, 3 times at most.

## How each shows

| Kind | Span ([telemetry](drafts/telemetry.md)) | API |
|---|---|---|
| A result, or a `DuplicateException` | `outcome` tag, Error status with the message | 400, 404 or 409, with the message |
| A slow step's failed attempt | Error status with the reason | none |
| A mistake | Error status, the exception recorded | 500, with no detail |
| Stopping | nothing | nothing |

A failure is **logged once**, by what decides what comes next, such as the event publisher. Code that lets an exception rise does not log it.
