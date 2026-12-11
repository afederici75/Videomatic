# Specifications

A specification is **one question to the database, with a name**. It holds the `Where`, the `OrderBy` and the paging, so that no handler holds any.

In Videomatic, "the `Video` that a Provider knows by this ID" is one: `SubmitVideoCommand` asks it before it fetches anything.

```csharp
/// <summary>The Video a Provider knows by this ID.</summary>
internal sealed class VideoByProviderVideoIdSpecification : SingleResultSpecification<Video>
{
    public VideoByProviderVideoIdSpecification(ProviderVideoId providerVideoId) => Query.Where(video =>
        video.ProviderVideoId.Provider == providerVideoId.Provider
        && video.ProviderVideoId.Value == providerVideoId.Value);
}
```

The handler then reads as a sentence, and holds no query:

```csharp
if (await known.AnyAsync(new VideoByProviderVideoIdSpecification(providerVideoId), cancellationToken))
{
    return Result.Conflict(VideoMessages.AlreadyInLibrary);
}
```

The library is Ardalis.Specification. A specification only **describes** the question. The [repository](drafts/persistence.md) runs it: `AnyAsync`, `FirstOrDefaultAsync`, `ListAsync`.

## By ID, no specification

Loading one aggregate by its ID is the one question the repository answers itself:

```csharp
var video = await videos.GetByIdAsync(command.VideoId, cancellationToken);
```

Do not write a specification for it. A specification is for any other question.

## Why

- **One place, one name.** The same question, asked by a command and a query, is written once.
- **Handlers stay thin.** A handler says what it wants, not how the database finds it.
- **Testable alone.** A specification is tested against a real database, without a handler.

## Start where it is used

A specification is **recommended**, not required on the first day. A question asked by one handler may start as a private nested class in that handler's file. When a second handler asks the same, move it to `Specifications/`, with a name that says what it finds.

It is still a specification at the start. Handlers do not hold LINQ of their own: the repository takes specifications only, so the `Where` has no other place to go. The move is a cut and paste.

## One result or many

A question that has at most one answer inherits `SingleResultSpecification<T>`, as above, and is named for the one thing: `VideoByProviderVideoIdSpecification`.

One that has many inherits `Specification<T>`, and is named for the group. A list's paging goes in, as constructor parameters. Not in Videomatic yet; the list from [queries](queries.md#a-list) would be:

```csharp
/// <summary>A page of Videos that match a search, in a chosen order.</summary>
internal sealed class VideosListSpecification : Specification<Video>
{
    public VideosListSpecification(ListVideosQuery query)
    {
        if (query.Search is not null)
        {
            Query.Search(video => video.Title, $"%{query.Search}%");
        }

        // Shown for the sort by title, ascending; the others are written alike. The ID last, so that no two rows tie.
        Query.OrderBy(video => video.Title).ThenBy(video => video.Id);
        // One more than the page, to tell whether there is a next.
        Query.Take(query.Limit + 1);
    }
}
```

## Rules

- Every query a handler makes goes through one. No query code in handlers.
- Loading by ID is the exception: `GetByIdAsync`, with no specification.
- `internal sealed`, in `Application/<aggregate>/Specifications/`.
- Named for what it finds, ending in `Specification`.
- Takes its criteria, and any page and size, as constructor parameters. No settable properties.
- Builds the query only: no database calls and no changes.
- Says nothing about tracking. See below.
- Tested against a real database.

## Tracking

*Tracking* is the database context watching the loaded rows, so that it knows what changed when it saves. A changed aggregate needs it. A row that is only read does not, and watching it costs time and memory.

The **repository** decides, not the specification:

- `IRepository` tracks, since what it loads is about to change.
- `IReadRepository` turns tracking off for everything it reads: a specification, `GetByIdAsync` and the plain list. No specification and no handler writes `AsNoTracking()`.

So a handler that only reads asks for `IReadRepository`, and gets this for free. See [persistence](drafts/persistence.md).
