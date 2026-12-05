# General rules

These hold for every type. Each kind of type also has its own guide:

| Domain | Application | Infrastructure |
|---|---|---|
| [Aggregates](aggregates.md) | [Commands](commands.md) | [Persistence](persistence.md) |
| [Entities](entities.md) | [Queries](queries.md) | |
| [Value objects](value-objects.md) | [Specifications](specifications.md) | |
| [Typed IDs](typed-ids.md) | [Domain event handlers](domain-event-handlers.md) | |
| [Domain events](domain-events.md) | [Integration events](integration-events.md) | |
| | [Integration event handlers](integration-event-handlers.md) | |

## C#

- One type per file. A nested `Validator` or `Handler` stays with its command or query, and a class's source-generated log messages go at the bottom of its file, in a class named after it, such as `ReserveStockHandlerLogging`.
- One `…Extensions` class per aggregate in `Application`, such as `OrderExtensions`, for whatever more than one place asks of it.
- Classes and records are `sealed` by default.
- Give each type and member the least visibility that works. Never use `InternalsVisibleTo`: test internal code through what is public, such as by sending a command or query.
- Primary constructors, with each dependency copied into a read-only field that refuses null, declared on one line:

  ```csharp
  private readonly IRepository<Order> _orders = orders ?? throw new ArgumentNullException(nameof(orders));
  ```

- A method that returns a task ends in `Async`. Names a library sets stay as they are, such as `Handle`, and `ISender.Send`, which mirrors it.
- Pass the `CancellationToken` through every call.
- Time comes from `TimeProvider`. A point in time is a `DateTimeOffset` in UTC.
- Log through source-generated methods, kept with the class that logs them.
- No magic strings or numbers.
- An enumeration numbers its members from 0, leaving none out, and writes each number.
- What is not meant to change is typed read-only, such as `IReadOnlyList<T>` or `IReadOnlyDictionary<TKey, TValue>`, its values too.
- Private constants, static tables, properties and methods go below the public and internal members, so a class opens with what it does. Only a constructor that Entity Framework requires comes after them. A dependency's field, and the field behind a property, stay at the top or beside that property.
- Use `[DebuggerDisplay]` to help debugging. Only [typed IDs](typed-ids.md) override `ToString()`.

## Failures

- An expected failure is returned as a result, not thrown.
- Two are thrown, and answered in one place. Handlers do not catch them.
  - `DuplicateException`: saving what may be saved only once. Only the database can tell.
  - `ValidationException`: a refused request whose response cannot carry a result.
- `AppException`: an [event handler](domain-event-handlers.md#when-the-work-cannot-be-done) cannot do its work, so the event is published again.
- `DomainException` means a rule of the domain was about to be broken, which is a mistake in the calling code.
- An exception's message says what is wrong with what was given, such as "An Order cannot be created without an address, and none was given." A fact about the domain, such as "An Order needs an address.", leaves the reader to work the problem out.
- A lookup in a command or query returns a result, not null.
- Parsing that can fail is a `TryParse` on the [value object](value-objects.md), with `Parse` for text already validated.

## What every request needs

- Tracing, validation and the transaction are pipeline behaviors, one for each concern. The span says who sent the request, how it ended and why it was refused.
- Which IDs a span is about, the handler says, with one line as soon as it knows them, such as `Activity.Current.TagVideo(video)`. Messages carry nothing for telemetry, and the domain knows nothing of it.
- A refusal's message never repeats what was sent, as it is recorded.

## Names

- Commands end in `Command`, queries in `Query`, domain events in `Event`, integration events in `IntegrationEvent`, specifications in `Specification`.
- A name says what something represents. Avoid `Helper`, `Manager` and `Utility`.

## Comments

- Public types and members get an XML comment explaining why. Skip the obvious ones.
- Inside methods, comment only what isn't obvious.
- No commented-out code.

## Layout

- One folder per aggregate:

  ```
  Domain/Orders/              Application/Orders/
    Order.cs                    Commands/
    Enumerations/               EventHandlers/
    Events/                     IntegrationEvents/
    ValueObjects/               Queries/
                                Services/
                                Specifications/
                                OrderExtensions.cs
                                OrderMessages.cs
  ```

- In `Application`, a feature folder holds only folders and its one extensions and messages classes. Background workers, the work of each Job, and the interfaces of what lies outside the app, such as a Provider or the Vault, go in `Services/`.

- Each project registers itself in a `DependencyInjection` class, with a method such as `AddApplication`.
- Namespaces used throughout a project go in its `GlobalUsings.cs`.
- The API and the command line stay thin: they send what `Application` declares and use its response types.
