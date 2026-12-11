# Queries

> **Draft.** Still being reworked. Follow it until a better version replaces it.

A query reads something without changing it.

## One thing

```csharp
public sealed record GetVideoQuery(VideoId VideoId) : IQuery<Result<VideoResponse>>
{
    internal sealed class Handler(IReadRepository<Video> videos)
        : IQueryHandler<GetVideoQuery, Result<VideoResponse>>
    {
        private readonly IReadRepository<Video> _videos = videos ?? throw new ArgumentNullException(nameof(videos));

        public async Task<Result<VideoResponse>> Handle(GetVideoQuery query, CancellationToken cancellationToken)
        {
            var video = await _videos.GetByIdAsync(query.VideoId, cancellationToken);
            return video is null ? Result.NotFound() : Result.Success(VideoResponse.From(video));
        }
    }
}
```

## A list

A list is never streamed: it returns one page, and the page says how to get the next. The caller says what it wants once, with a filter and a sort. The page carries a token that holds all of that and where the page ended, so each next call sends only the token.

```
GET /videos?filter=state eq Failed and (providerid contains Un1Y or added ge 150)&sort=-state,added&limit=20
→ { "items": [ …20 items… ], "next": "eyJ…" }

GET /videos?token=eyJ…
→ { "items": [ …20 items… ], "next": null }        ← the last page
```

```csharp
public sealed record ListVideosQuery(string? Filter = null, string? Sort = null, int? Limit = null, string? Token = null)
    : IQuery<Result<Page<VideoListItem>>>
{
    internal sealed class Validator : AbstractValidator<ListVideosQuery>
    {
        public Validator() => RuleFor(query => query).MustBeAValidListRequest(VideoListMap.Instance);
    }

    internal sealed class Handler(IReadRepository<Video> videos)
        : IQueryHandler<ListVideosQuery, Result<Page<VideoListItem>>>
    {
        private readonly IReadRepository<Video> _videos = videos ?? throw new ArgumentNullException(nameof(videos));

        public async Task<Result<Page<VideoListItem>>> Handle(ListVideosQuery query, CancellationToken cancellationToken)
        {
            var request = ListRequest<VideoField>.Parse(query.Filter, query.Sort, query.Limit, query.Token);
            var rows = await _videos.ListAsync(new VideosListSpecification(request, VideoListMap.Instance), cancellationToken);
            return Result.Success(Page.Of(request, rows, VideoListMap.Instance, VideoListItem.From));
        }
    }
}
```

The list types are written once, in the shared kernel, when the first list needs them: `ListRequest<TField>`, `Page<T>`, `Sort<TField>`, `FilterExpression<TField>`, `ListMap<T>` and the token. An aggregate adds only its field enumeration, its map and its specification.

### From text to a query

Text is turned into [value objects](../value-objects.md) first, and only they are turned into a LINQ query:

1. **Parse.** `ListRequest<TField>.TryParse` reads the filter, the sort and the limit, or decodes the token, into value objects: a `FilterExpression<TField>` tree of `Comparison`, `And` and `Or`, and a list of `Sort<TField>`. It says what is wrong and where, such as "The filter has no value after `eq`, at position 14."
2. **Check against the map.** The validator asks the map whether each field may be filtered or sorted, whether its operator is allowed and whether its value reads as the field's type.
3. **Translate.** The specification builds the `Where`, the `OrderBy` and the cursor's condition from the same value objects and the map's expressions. Nothing in it reads text.

The handler only parses again, with `Parse`, text the validator has already accepted.

### Fields

A list's fields are an enumeration, and its map says what each one means. The map is the one place a field is declared, and it serves the filter, the sort and the cursor:

```csharp
public enum VideoField { State = 0, ProviderId = 1, Added = 2 }

public sealed class VideoListMap : ListMap<Video, VideoField>
{
    public static VideoListMap Instance { get; } = new();

    private VideoListMap() => Fields(
        Field(VideoField.State, video => video.State, FilterOperators.Equality),
        Field(VideoField.ProviderId, video => video.ProviderVideoId.Value, FilterOperators.Equality | FilterOperators.Contains),
        // IDs grow, so ID order is the order added.
        Field(VideoField.Added, video => video.Id, FilterOperators.Comparison));
}
```

- The text names a field as its enumeration member, in any case: `providerid`.
- The map is the list's fixed set. Anything else is refused: "There is no field `size` to filter by."
- Its expressions are what Entity Framework translates, so a field that needs a join or a computation does not belong in it.
- A field used to sort is never null, so that every row has a place. The ID is added as the last sort, so that no two rows tie.

### Filter text

```
state eq Failed and (providerid contains Un1Y or added ge 150)
```

- A comparison is a field, an operator and a value. Operators: `eq`, `ne`, `gt`, `ge`, `lt`, `le`, `contains`. A value with spaces, such as `"lo fi"`, is in double quotes.
- `and` binds tighter than `or`. Parentheses group. There is no `not`: use `ne`.
- Each field takes only the operators its map allows, such as `eq` and `ne` for a state, and its value must read as the field's type.

### Sort text

```
-state,added
```

A field name, with a minus for descending, and several separated by commas. The default is the list's own order, such as `added`.

### Limit

`limit` is the size of a page. It defaults to 50 and is at most 100: a bigger one is refused, as "The limit given is 500, and at most 100 is allowed."

### The token

- `next` is an opaque text. It holds the filter, the sorts and the limit of the first call, and the values of the last row, so the next call needs nothing else. The caller never builds one or reads one.
- A call gives either criteria or a token, never both. A token given with a filter, a sort or a limit is refused: "A token already holds the filter, the sort and the limit; give one or the other."
- A token that is damaged or no longer fits the list is refused as "The token given is not valid." It holds nothing secret, so it is not signed.
- It is cheap however far in a list is: the next page starts from the last row's values and does not count the rows before it. Rows added or removed meanwhile never make it skip or repeat one.

### The page

```csharp
public sealed record Page<T>(IReadOnlyList<T> Items, string? Next);
```

`Next` is null on the last page. A list with no matches is an empty page. There is no total: counting every match on every page costs a second query. A list that needs one gets a count query of its own.

## Rules

- A sealed record ending in `Query`. Its inputs are constructor parameters.
- One thing returns `Result<T>`. A list returns `Result<Page<T>>`, never a stream.
- Nested `Handler` and `Validator` as in [commands](../commands.md). The handler implements `IQueryHandler`.
- Uses `IReadRepository` only. It saves nothing and raises nothing.
- Loads by ID with `GetByIdAsync`, and everything else with a [specification](specifications.md).

## Response types

- Sealed records of their own, in `Queries/`. Never an aggregate.
- One thing ends in `Response`. A list's items are named for what each is, such as `VideoListItem`.
- They keep [typed IDs](../typed-ids.md).
