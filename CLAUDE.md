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
- Primary constructors, with each dependency copied into a read-only field.
- Time comes from `TimeProvider`.
- Pass the `CancellationToken` through every call.
- Log through source-generated methods.
- No magic strings or numbers.

## Comments

- Public types and members get an XML comment explaining why. Skip the obvious ones.
- Inside methods, comment only what isn't obvious.

## Names

- Commands end in `Command`, domain events in `Event`, queries in `Query`: `SubmitVideoCommand`, `VideoSubmittedEvent`.

## IDs

- The database assigns integer IDs, wrapped in typed IDs such as `VideoId`.
- An event raised before its aggregate's first save is rehydratable: after the insert it takes the ID, and any other value the database set. The aggregate and its events are saved in one transaction.
- A Provider's ID is never the key.

## Aggregates

- Every aggregate is a state machine, with a static `Create` factory, private setters and guarded state changes.
- Methods are named after the events they raise.
- Aggregates refer to each other by typed ID.

## Events

- An event carries IDs, plus only what a handler needs as it was.
- Every event has a handler.
- A handler is safe to run twice and never sends a command.

## Commands

- A command is a record with a nested `Handler`.
- Expected failures are returned as a result, not thrown.

## Tests

- xUnit, in one test project whose folders mirror the source.
- Classes are named `VideoFixture`; methods are sentences, such as `Retry_does_nothing_unless_failed`.
- Fakes are written by hand, with no mocking library.
- The database (a throwaway PostgreSQL container) and vault files are real; YouTube and transcription are faked.
- Tests against real YouTube or the graphics card run only when asked. Check free graphics memory first.
