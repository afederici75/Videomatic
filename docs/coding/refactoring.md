# Code to change after the guides

The guides are the target. This lists where the code differs from them, so that the refactoring session starts from a list. Nothing here is built before a slice needs it, except in that session.

## Commands and queries

- **Nested `Response`.** `SubmitVideoResponse` becomes `SubmitVideoCommand.Response`, written as in [commands](commands.md). The API must name its schemas after the outer type too, or every nested `Response` becomes one schema. Tested: see [commands](commands.md#a-nested-response-and-openapi). The generated client keeps overriding each operation to return `HttpResponseMessage`, and reads the `Response` itself.
- **`FetchDetailsCommand` and `DetailsJobWorker` go.** Nothing inside the app sends a command. The step becomes a [domain event handler](drafts/domain-event-handlers.md) in a lane. Which event starts it is not decided: `VideoSubmittedEvent` is in no lane yet.
- **`ListVideosQuery` streams.** Lists return pages, as in [queries](queries.md): a search, a sort, a limit and a position, and a nested `Response` in place of `VideoListItem`. Built with the first slice that needs a list. The one-Video lookup it does today (`AddressOrId`) becomes a search on the Provider's ID.
- **`ValidationException`** in `ValidationBehavior`, `RefusalExtensions` and `RefusalExceptionHandler` is dropped: only `DuplicateException` is thrown for a refusal. See [failures](drafts/failures.md).

## Specifications

- **`VideosSpecification`** does two things (all Videos, or the one a Provider knows) and says `AsNoTracking`, which the repository decides. It becomes `VideoByProviderVideoIdSpecification`, and the list gets its own. See [specifications](specifications.md).
- **`NextVideoNeedingDetailsSpecification`** goes with `DetailsJobWorker`.

## Domain

- **`VideoId`** has a `[JsonConverter]` attribute; `JobId` has none. Neither should. See [typed IDs](typed-ids.md).
- **`ProviderVideoId`** is a positional record that overrides `ToString()`, and `Parse` throws `FormatException`. It becomes a written constructor with get-only properties, `ToString()` goes to an extension method, and `Parse` throws `DomainException`. See [value objects](value-objects.md).
