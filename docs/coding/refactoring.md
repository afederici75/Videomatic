# Code to change after the guides

The guides are the target. This lists where the code differs from them, so that the refactoring session starts from a list. Nothing here is built before a slice needs it, except in that session.

## Commands and queries

- **Nested `Response`.** `SubmitVideoResponse` becomes `SubmitVideoCommand.Response`, written as in [commands](commands.md). The API must name its schemas after the outer type too, or every nested `Response` becomes one schema. Tested: see [commands](commands.md#a-nested-response-and-openapi). The generated client keeps overriding each operation to return `HttpResponseMessage`, and reads the `Response` itself.
- **`FetchDetailsCommand` and `DetailsJobWorker` go.** Nothing inside the app sends a command. The step becomes a [domain event handler](domain-event-handlers.md) in a lane. Which event starts it is not decided: `VideoSubmittedEvent` is in no lane yet.
- **`ListVideosQuery` streams.** Lists return pages, as in [queries](queries.md): a search, a sort, a limit and a position, and a nested `Response` in place of `VideoListItem`. Built with the first slice that needs a list. The one-Video lookup it does today (`AddressOrId`) becomes a search on the Provider's ID.
- **`ValidationException`** in `ValidationBehavior`, `RefusalExtensions` and `RefusalExceptionHandler` is dropped: only `DuplicateException` is thrown for a refusal. See [failures](failures.md).

## Specifications

- **`VideosSpecification`** does two things (all Videos, or the one a Provider knows) and says `AsNoTracking`, which the repository decides. It becomes `VideoByProviderVideoIdSpecification`, and the list gets its own. See [specifications](specifications.md).
- **`NextVideoNeedingDetailsSpecification`** goes with `DetailsJobWorker`.

## Layout

- **Services sit at the feature's root.** `IVault`, `IVideoDetailsFetcher` and `VideoDetails` are in `Application/Videos/`, and move to `Application/Videos/Services/`. See [general](general.md#layout).

## Persistence

- **One repository class serves both interfaces, and tracks.** `EfRepository<T>` is registered for `IRepository<T>` and `IReadRepository<T>`. The read side becomes its own class that turns tracking off, as in [persistence](persistence.md#repositories).
- **`ITraceable` goes.** Only `Job` implements it, so that `DetailsJobWorker` can start its span under the span the `Job` was added in. With the worker gone, nothing reads `Job.TraceParent`: a handler runs under the saved event's trace, which the outbox row keeps on its own. Removes `ITraceable`, `Job.TraceParent`, `TraceableEntityInterceptor`, the `TraceParent` column of `Jobs` (a migration) and the `Job` tests that check it.

## Shared kernel

Each is built with the first slice that needs it, not before.

- **`Page<T>` and `Page.Of`**, with `DefaultLimit` (50) and `MaxLimit` (100): the page of a list, and the extra row that tells whether a next page exists. See [queries](queries.md#the-page).
- **The position token**: its writing and reading, and the Validator rule `MustBeAPosition` that refuses a damaged one. See [queries](queries.md#why-a-token).
- **The read repository** that does not track: see Persistence above.
- **Later, only when a list needs them**: a token that holds the whole request, filters, sorts, the parser into value objects, and the map for each list. See [queries](queries.md#upcoming-in-the-shared-kernel).

## Domain

- **`VideoId`** has a `[JsonConverter]` attribute; `JobId` has none. Neither should. See [typed IDs](typed-ids.md).
- **`ProviderVideoId`** is a positional record that overrides `ToString()`, and `Parse` throws `FormatException`. It becomes a written constructor with get-only properties, `ToString()` goes to an extension method, and `Parse` throws `DomainException`. See [value objects](value-objects.md).
