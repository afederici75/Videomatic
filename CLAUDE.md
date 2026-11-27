# Videomatic

Read `GLOSSARY.md` and `docs/adr/` before writing code. Planning decisions are in GitHub issue #1 and its sub-issues.

## How we build

- Work in vertical slices. Add no type, event or abstraction until a working slice uses it.
- Write the test first.
- Start from an empty solution. Copy older code file by file, only when needed.

## Build settings

- .NET 11, nullable on, warnings as errors.
- Package versions live in one file.

## Words

- Use the glossary's terms in every name, and none it lists under _Avoid_.
- Never mention where code or ideas came from, in code, comments, docs, commits or issues. This covers outside people, companies and anyone's earlier work. Libraries, their documentation, YouTubeUtils and the first C# port may be named.

## C#

- One type per file.
- Classes and records are `sealed` by default.
- Primary constructors, with each dependency copied into a read-only field that refuses null: `?? throw new ArgumentNullException(nameof(videos))`.
- Time comes from `TimeProvider`.
- Pass the `CancellationToken` through every call.
- Log through source-generated methods.
- No magic strings or numbers.

## Comments

- Public types and members get an XML comment explaining why. Skip the obvious ones.
- Inside methods, comment only what isn't obvious.

## Layout

- One folder per aggregate. In `Domain` it holds `ValueObjects/`, `Enumerations/` and `Events/`; in `Application`, `Commands/`, `Queries/` and `Specifications/`.
- Each project registers itself in a `DependencyInjection` class, with a method such as `AddApplication`.
- Namespaces used throughout a project go in its `GlobalUsings.cs`.
- `Api` and the command line stay thin: they send what `Application` declares and use its response types.

## Names

- Commands end in `Command`, domain events in `Event`, queries in `Query`: `SubmitVideoCommand`, `VideoSubmittedEvent`.

## IDs

- The database assigns integer IDs, wrapped in typed IDs such as `VideoId`.
- An event raised before its aggregate's first save is rehydratable: after the insert it takes the ID, and any other value the database set. The aggregate and its events are saved in one transaction.
- A Provider's ID is never the key.
- A typed ID implements `IStronglyTypedId`, and carries the JSON converter attribute so that it travels as a number.

## Aggregates

- Every aggregate is a state machine, with a static `Create` factory, private setters and guarded state changes.
- Methods are named after the events they raise.
- `Create` checks its arguments; the one constructor is private and takes none.
- Aggregates refer to each other by typed ID.

## Events

- An event carries IDs, plus only what a handler needs as it was.
- Every event has a handler.
- A handler is safe to run twice and never sends a command.

## Commands and queries

- A command or query is a record with a nested `Handler` and, if it has rules, a nested `Validator`.
- Each returns its own response types, never an aggregate. A list's items are named for what each is, such as `VideoListItem`.
- Expected failures are returned as a result, not thrown. Two are thrown, and answered in one place: saving what may be saved only once (`DuplicateException`), and a refused query whose response cannot carry a result.
- A query that lists returns `IAsyncEnumerable`, empty when nothing matches.
- Lookups return a result, not null. Parsing that can fail is a `TryParse` on the value object, with `Parse` for text already validated.
- A handler does not repeat its validator's checks.
- Handlers reach data through `IRepository` or `IReadRepository`, with specifications. A repository saves as it adds; a handler never calls `SaveChanges` or manages a transaction.
- What every request needs, such as tracing, logging, validation and the transaction, is a pipeline behavior, one for each concern.
- Messages carry nothing for telemetry: logs and spans take the typed IDs they hold.
- The command line sends the same commands and queries, with handlers of its own that carry them to the app.

## Tests

- xUnit, in one test project whose folders mirror the source.
- Classes are named `VideoFixture`; methods are sentences, such as `Delete_does_nothing_once_deleted`.
- Fakes are written by hand, with no mocking library.
- The database (a throwaway PostgreSQL container) and vault files are real; YouTube and transcription are faked.
- Tests against real YouTube or the graphics card run only when asked. Check free graphics memory first.
