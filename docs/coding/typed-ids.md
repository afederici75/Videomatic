# Typed IDs

A typed ID is an identity with a type of its own, so one kind of ID cannot be passed where another is expected.

```csharp
void Fail(int videoId, int jobId)
```

Nothing stops a caller swapping the two. With typed IDs the compiler does:

```csharp
void Fail(VideoId videoId, JobId jobId)
```

In Videomatic, `VideoId` is one:

```csharp
/// <summary>The database's number for a Video, typed so it cannot be mistaken for another number.</summary>
public readonly record struct VideoId(int Value) : IStronglyTypedId<int>
{
    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
}
```

`JobId`, the ID of a child [entity](entities.md), is written the same way.

It is a [value object](value-objects.md) that only names something.

## What it wraps

`IStronglyTypedId<TValue>` takes any one value: a number, a string, a `Guid`. Videomatic wraps an `int`, because the database assigns the key and a number is the cheapest to index and join.

A key made of several parts does not fit: the interface has one `Value`. Nothing here needs one. If something does, that ID is a value object of its own, and the shared kernel's convention is extended for it then.

## Rules

- A `readonly record struct` that implements `IStronglyTypedId`.
- The **database assigns** it. A `Video` has no ID until it is saved, and its ID is `0` until then.
- One for each aggregate and child entity, named after it, in the `ValueObjects/` folder of its feature.
- No check on the number. See below.
- No implicit conversion to or from the number.
- No serialization attributes. Whatever writes or reads JSON registers the shared kernel's converter in its options, so that an ID travels as a number.
- Saved as the number by a [convention](persistence.md), with nothing to configure for each property.
- Overrides `ToString()` to print the number. It is the one type that does.

### Why it prints

A record struct prints all its parts: `$"Video {id}"` gives `Video VideoId { Value = 5 }`. Logs, exception messages and span tags are full of IDs, and `Video 5` is what we want to read there. A [value object](value-objects.md) has no such need; text for it is an extension method.

### No negative numbers, and no check

The database starts at 1 and never goes below. A negative ID can only come from a mistake in the code or from what a caller typed, and then nothing has that ID, so a [query](queries.md) answers not found. That is already the right answer.

A check could not make the type safe in any case: `default(VideoId)` is `0` and skips the constructor, and `0` is also what a new, unsaved `Video` holds.

## Where it is used

Inside the app: aggregates, repositories, handlers and [domain events](domain-events.md).

What crosses the app's edge carries the plain number: a [command](commands.md), a [query](queries.md), their responses and an [integration event](integration-events.md). Callers know nothing of our types. The handler wraps the number as soon as it has it:

```csharp
var video = await videos.GetByIdAsync(new VideoId(command.VideoId), cancellationToken);
```

A Provider's ID is not one. `ProviderVideoId` is a [value object](value-objects.md) that says which Video a Provider means, and is never the key.
