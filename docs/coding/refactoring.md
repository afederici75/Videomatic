# Code to change after the guides

The guides are the target. This lists where the code differs from them. Each item waits for the slice that needs it.

## Commands and queries

- **`ListVideosQuery` is not paged.** It returns every Video as a `Result<IReadOnlyList<Item>>`. Lists return pages, as in [queries](queries.md): a search, a sort, a limit and a position, and a nested `Response`. Built with the first slice that needs a list.

## Persistence

- **Saved events are a queue, but one reader takes them all.** A row has a due time and a claim with a lease, and a save sends a `NOTIFY`. What waits for the `Worker` is the choice of event types for each lane, so that `ReadAsync` takes the types of one lane, and the renewal of a claim while a slow step runs. See [how a lane reads](domain-event-handlers.md#how-a-lane-reads).

## Shared kernel

Each is built with the first slice that needs it, not before.

- **`Page<T>` and `Page.Of`**, with `DefaultLimit` (50) and `MaxLimit` (100): the page of a list, and the extra row that tells whether a next page exists. See [queries](queries.md#the-page).
- **The position token**: its writing and reading, and the Validator rule `MustBeAPosition` that refuses a damaged one. See [queries](queries.md#why-a-token).
- **Later, only when a list needs them**: a token that holds the whole request, filters, sorts, the parser into value objects, and the map for each list. See [queries](queries.md#upcoming-in-the-shared-kernel).
