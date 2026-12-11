# Videomatic

Read `GLOSSARY.md` and `docs/adr/` before writing code. Planning decisions are in GitHub issue #1 and its sub-issues.

## Coding guides

Before writing or changing a type, read [`docs/coding/drafts/general.md`](docs/coding/drafts/general.md) and the guide for its kind:

- Domain: [aggregates](docs/coding/aggregates.md), [entities](docs/coding/entities.md), [value objects](docs/coding/drafts/value-objects.md), [typed IDs](docs/coding/drafts/typed-ids.md), [domain events](docs/coding/drafts/domain-events.md)
- Application: [commands](docs/coding/drafts/commands.md), [queries](docs/coding/drafts/queries.md), [specifications](docs/coding/drafts/specifications.md), [domain event handlers](docs/coding/drafts/domain-event-handlers.md), [integration events](docs/coding/drafts/integration-events.md), [integration event handlers](docs/coding/drafts/integration-event-handlers.md)
- Infrastructure: [persistence](docs/coding/drafts/persistence.md)
- Across layers: [failures](docs/coding/drafts/failures.md), [telemetry](docs/coding/drafts/telemetry.md)

Guides in `docs/coding/drafts/` are still being reworked; follow them until a better version replaces them. New and changed code follows the guides; some older code does not yet. Their examples are about orders, not this project.

## How we build

- Work in vertical slices. Domain classes come first and complete, with their events. Elsewhere, add no type or abstraction until a working slice uses it.
- Write the test first.
- Start from an empty solution. Copy older code file by file, only when needed.

## Build settings

- .NET 11, nullable on, warnings as errors.
- Package versions live in one file.

## Words

- Use the glossary's terms in every name, and none it lists under _Avoid_.
- Never mention where code or ideas came from, in code, comments, docs, commits or issues. This covers outside people, companies and anyone's earlier work. Libraries, their documentation, YouTubeUtils and the first C# port may be named.

## This project

- A Provider's ID is never the key.
- The command line sends the same commands and queries, with handlers of its own that carry them to the app.

## Tests

- xUnit, in one test project whose folders mirror the source.
- Classes are named `VideoFixture`; methods are sentences, such as `Delete_does_nothing_once_deleted`.
- Fakes are written by hand, with no mocking library.
- The database (a throwaway PostgreSQL container) and vault files are real; YouTube and transcription are faked.
- Tests against real YouTube or the graphics card run only when asked. Check free graphics memory first.
