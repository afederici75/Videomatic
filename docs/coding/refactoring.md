# Code to change after the guides

The guides are the target. This lists where the code differs from them. Each item waits for the slice that needs it.

## Commands and queries

- **`ListVideosQuery` is not paged.** Its `Response` holds every Video in `Items`, and no `Next`. Lists return pages, as in [queries](queries.md): a search, a sort, a limit and a position, and a nested `Response`. Built with the first slice that needs a list.

## Persistence

- **A slow step is not yet looked after on a restart.** The lane renews the lease and stops the work of a Deleted Video, but a failed attempt does not yet hand its event out again at the Job's next start, a shutdown does not yet hand the attempt back with `JobReleased`, and a handler run again after a crash does not yet find its Job claimed. See [a slow step](domain-event-handlers.md#a-slow-step).
- **The graphics lane and the download and transcription handlers.** Built with steps 3 and 4.

## Shared kernel

Each is built with the first slice that needs it, not before.

- **`Page<T>` and `Page.Of`**, with `DefaultLimit` (50) and `MaxLimit` (100): the page of a list, and the extra row that tells whether a next page exists. See [queries](queries.md#the-page).
- **The position token**: its writing and reading, and the Validator rule `MustBeAPosition` that refuses a damaged one. See [queries](queries.md#why-a-token).
- **Later, only when a list needs them**: a token that holds the whole request, filters, sorts, the parser into value objects, and the map for each list. See [queries](queries.md#upcoming-in-the-shared-kernel).
