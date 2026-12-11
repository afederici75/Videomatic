# Code to change after the guides

The guides are the target. This lists where the code differs from them, so that the refactoring session starts from a list. Nothing here is built before a slice needs it, except in that session.

## Commands and queries

- **Nested `Response`.** `SubmitVideoResponse` becomes `SubmitVideoCommand.Response`, written as in [commands](drafts/commands.md). The API must name its schemas after the outer type too, or every nested `Response` becomes one schema. Tested: see [commands](drafts/commands.md#a-nested-response-and-openapi). The generated client keeps overriding each operation to return `HttpResponseMessage`, and reads the `Response` itself.
- **`FetchDetailsCommand` and `DetailsJobWorker` go.** Nothing inside the app sends a command. The step becomes a [domain event handler](drafts/domain-event-handlers.md) in a lane. Which event starts it is not decided: `VideoSubmittedEvent` is in no lane yet.
- **`ListVideosQuery` streams.** Lists return pages, as in [queries](drafts/queries.md). Built with the first slice that needs a list.
- **`ValidationException`** in `ValidationBehavior`, `RefusalExtensions` and `RefusalExceptionHandler` is dropped: only `DuplicateException` is thrown for a refusal. See [failures](drafts/failures.md).

## Domain

- **`VideoId`** has a `[JsonConverter]` attribute; `JobId` has none. Neither should. See [typed IDs](typed-ids.md).
- **`ProviderVideoId`** is a positional record that overrides `ToString()`, and `Parse` throws `FormatException`. It becomes a written constructor with get-only properties, `ToString()` goes to an extension method, and `Parse` throws `DomainException`. See [value objects](value-objects.md).
