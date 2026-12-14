# Queries

A query reads something and **changes nothing**. It is a question, such as "which `Video`s have failed?", where a [command](commands.md) is an instruction.

A query is built like a command: one type that holds the query itself, its `Validator`, its `Handler` and its `Response`. Read one file, and you know the whole feature. What a command does and a query does not:

- It uses `IReadRepository` only. It saves nothing and raises no event.
- It runs in no transaction.
- It leaves no trace of its own. See [telemetry](telemetry.md).

There are two kinds: a query for **one thing**, and a query for **a list**.

## One thing

Not in Videomatic yet; asking for one `Video` by its ID would be. A `Video` has no title or description yet, so the example assumes them:

```csharp
public sealed record GetVideoQuery(int VideoId) : IQuery<Result<GetVideoQuery.Response>>
{
    public sealed record Response(
        int Id, string Title, string Description, string State, string Address, string? NoteLocation)
    {
        internal static Response From(Video video) => new(
            video.Id.Value, video.Title, video.Description, video.State.ToString(),
            video.ProviderVideoId.ToAddress(), video.NoteLocation?.Value);
    }

    internal sealed class Handler(IReadRepository<Video> videos)
        : IQueryHandler<GetVideoQuery, Result<Response>>
    {
        public async Task<Result<Response>> Handle(GetVideoQuery query, CancellationToken cancellationToken)
        {
            var video = await videos.GetByIdAsync(new VideoId(query.VideoId), cancellationToken);
            return video is null ? Result.NotFound(VideoMessages.NotFound) : Result.Success(Response.From(video));
        }
    }
}
```

Trimmed: the real handler keeps its dependencies in guarded fields.

The `Response` here is the **whole** `Video`, as a page about it would show it. A list's `Item` below is the short form, with only what a row needs. They are two types because they answer two questions, and each may grow without the other: a list does not carry the description of every `Video`, and a detail page does not need the paging. Sharing one type would tie the two contracts together.

It returns `Result.Success(response)`, or `Result.NotFound(message)` when there is nothing. A query has no `Created`, and no `Conflict`: it changes nothing to conflict with. See [commands](commands.md#what-it-returns) for the rest of the table.

## A list

A list is **never streamed**. It returns one page, and the page says how to get the next:

```
GET /videos?search=lo fi&sort=title&descending=true&limit=20
→ { "items": [ …20 items… ], "next": "eyJ…" }

GET /videos?search=lo fi&sort=title&descending=true&limit=20&after=eyJ…
→ { "items": [ …20 items… ], "next": null }        ← the last page
```

Videomatic's `Video` has no title, description or tags yet, so the example assumes them. It is the canonical list: a **search** over a few fields, one switch, and a **sort** by one of three fields, in either direction.

```csharp
public sealed record ListVideosQuery(
    string? Search = null, bool IncludeTags = false,
    VideoSort Sort = VideoSort.Added, bool Descending = false,
    int Limit = Page.DefaultLimit, string? After = null)
    : IQuery<Result<ListVideosQuery.Response>>
{
    public sealed record Response(IReadOnlyList<Item> Items, string? Next);

    public sealed record Item(int Id, string Title, string State)
    {
        internal static Item From(Video video) => new(video.Id.Value, video.Title, video.State.ToString());
    }

    internal sealed class Validator : AbstractValidator<ListVideosQuery>
    {
        public Validator()
        {
            RuleFor(query => query.Sort).IsInEnum();
            RuleFor(query => query.Limit).InclusiveBetween(1, Page.MaxLimit);
            RuleFor(query => query.After).MustBeAPosition().When(query => query.After is not null);
        }
    }

    internal sealed class Handler(IReadRepository<Video> videos)
        : IQueryHandler<ListVideosQuery, Result<Response>>
    {
        public async Task<Result<Response>> Handle(ListVideosQuery query, CancellationToken cancellationToken)
        {
            var rows = await videos.ListAsync(new VideosListSpecification(query), cancellationToken);
            var page = Page.Of(rows, query.Limit, Item.From, VideosListSpecification.PositionOf(query));
            return Result.Success(new Response(page.Items, page.Next));
        }
    }
}

public enum VideoSort { Added = 0, Title = 1, State = 2 }
```

- The `Response` is what the caller gets back, as in a command: the rows, and where the next page starts. An `Item` is one row. Both are plain data to carry, and hold no rules.
- The search is one text, looked for in the title and the description. `IncludeTags` adds the tags to where it looks.
- The [specification](specifications.md) builds the `Where` and the `OrderBy` from the query. The ID is added as the last sort, so that no two rows tie.
- A sort can only use a field that is never null, so that every row has a place.

### The page

`Page<T>` is a small type of the shared kernel, `Page<T>(IReadOnlyList<T> Items, string? Next)`, that `Page.Of` builds. A query copies it into its own `Response`, so that the contract stays in the query's file.

`Next` is null on the last page. A list with no matches is an empty page, not `NotFound`. There is no total: counting every match on every page costs a second query. A list that needs one gets a query of its own for the count.

`Page.Of` asks the specification for one row more than the limit. The extra row only tells whether a next page exists, and is not returned.

`limit` defaults to 50 and is at most 100. A bigger one is refused.

### Why a token

`Next` is **opaque** text: the sort values of the page's last row. The caller sends it back as `After`, with the same search and sort, and the next page starts from there:

```sql
WHERE (title, id) > (@lastTitle, @lastId) ORDER BY title, id LIMIT 21
```

The database goes straight to that row in the index. It does not count and throw away the rows before it, as a page *number* (`OFFSET 5000`) must, so the tenth page and the thousandth cost the same. Rows added or removed meanwhile never make it skip or repeat one.

That makes **endless scrolling** cheap. It also suggests a rule: a person who is not happy with the first few hundred results needs a better search, not more pages. A list offers no jump to page 500.

A token that is damaged, or does not fit the sort, is refused as `Invalid`. It holds nothing secret, so it is not signed.

## Upcoming in the shared kernel

The canonical list is enough until the first list that needs more. What would be added, in the shared kernel, so that every aggregate uses it. None of it is built:

- **A token that holds everything.** The first call gives the search and the sort. Its `Next` holds those and the last row, so each next call sends the token alone.
- **Filters** as text, `state eq Failed and (title contains lo or added ge 150)`: a field, an operator (`eq`, `ne`, `gt`, `ge`, `lt`, `le`, `contains`) and a value, with `and`, `or` and parentheses.
- **Sorts** as a list, each with a direction: `-state,added`.
- **Our own parser**, which turns that text into [value objects](value-objects.md) first (a filter tree and a list of sorts), and only they into a LINQ query. Nothing downstream reads text, and it says what is wrong and where.
- **A map for each aggregate's list**, which declares its fields once, with the operators each allows, and serves the filter, the sort and the token.

## Shape

- A `sealed record` ending in `Query`, named for what it asks. Its inputs are constructor parameters.
- Returns `Result<Response>`, never a stream.
- A nested `public sealed record Response`, as in [commands](commands.md). Never an aggregate. Gives IDs as plain numbers; see [typed IDs](typed-ids.md).
- For a list, `Response` holds `Items` and `Next`, and a nested `public sealed record Item` is one row.
- A nested `internal sealed` `Handler`, which implements `IQueryHandler`.
- A nested `internal sealed` `Validator`, only if there are rules. As in [commands](commands.md#validator), it reads only what the handler does not.
- Loads by ID with `GetByIdAsync`, and everything else with a specification.
- Lives in `Queries/` under its feature's folder in `Application`.
