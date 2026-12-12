# General rules

These hold for **every** type. Each kind of type also has its own guide, and this page says where to find it.

## The guides

| Domain | Application | Infrastructure |
|---|---|---|
| [Aggregates](aggregates.md) | [Commands](commands.md) | [Persistence](persistence.md) |
| [Entities](entities.md) | [Queries](queries.md) | |
| [Value objects](value-objects.md) | [Specifications](specifications.md) | |
| [Typed IDs](typed-ids.md) | [Domain event handlers](domain-event-handlers.md) | |
| [Domain events](domain-events.md) | [Integration events](integration-events.md) | |
| | [Integration event handlers](integration-event-handlers.md) | |

How an event is saved, read and handled is in [how an event travels](events-and-lanes.md). Two more hold across the layers: [failures](failures.md) and [telemetry](telemetry.md). Tips and designs that no one guide owns are in [ideas](ideas.md). Where the code still differs from the guides is in [refactoring](refactoring.md).

## How a request flows

Submitting a video shows how the kinds fit together:

1. The `Api` or the command line sends a **command**. Its Validator checks the input. See [commands](commands.md).
2. Its Handler asks a **specification** whether the `Video` is known, creates the `Video` **aggregate**, and saves it. See [aggregates](aggregates.md).
3. The `Video` registered a **domain event**, saved in the same transaction. See [domain events](domain-events.md).
4. The `Worker` reads the saved event and runs its **handlers**, which do the rest of the work, such as fetching the details. See [domain event handlers](domain-event-handlers.md).

Each step has one job, and none reaches past its neighbour.

## C#

- One type per file. A nested `Validator` or `Handler` stays with its command or query.
- Classes and records are `sealed` by default.
- Give each type and member the least visibility that works. Never use `InternalsVisibleTo`: test internal code through what is public, such as by sending a command or query.
- Primary constructors, with each dependency copied into a read-only field that refuses null, declared on one line:

  ```csharp
  private readonly IRepository<Video> _videos = videos ?? throw new ArgumentNullException(nameof(videos));
  ```

  The guides leave these lines out of their examples, to keep them short.

- A method that returns a task ends in `Async`. Names a library sets stay as they are, such as `Handle`, and `ISender.Send`, which mirrors it.
- Pass the `CancellationToken` through every call.
- Keep methods short. A part of a method that forms one step with a name, such as deciding whether work may start, becomes a method of its own. When the caller must then either stop or carry on, that method returns a `bool` and starts with `Try`: `true` means carry on.
- Do not keep growing a class. A method that needs only the type's public members, such as a question about its state or a lookup, is an [extension method](#extension-methods), not a new member.
- Time comes from `TimeProvider`. A point in time is a `DateTimeOffset` in UTC.
- No magic strings or numbers.
- An enumeration numbers its members from 0, leaving none out, and writes each number.
- What is not meant to change is typed read-only, such as `IReadOnlyList<T>` or `IReadOnlyDictionary<TKey, TValue>`, its values too.
- Private constants, static tables, properties and methods go below the public and internal members, so a class opens with what it does. Only a constructor that Entity Framework requires comes after them. A dependency's field, and the field behind a property, stay at the top or beside that property.
- Use `[DebuggerDisplay]` to help debugging. Only [typed IDs](typed-ids.md) override `ToString()`.

## Extension methods

A class holds its state and the changes that guard it. What can be asked or worked out from its public members goes in an extension class, so the class does not grow with every caller's need:

```csharp
public static class JobExtensions
{
    public static bool IsHeld(this Job job, DateTimeOffset now) =>
        job.State == JobState.Running && now < job.LeaseUntil;
}
```

- A method that changes state, or needs a private member, stays on the class.
- The class is named for the type, ending in `Extensions`, such as `JobExtensions`.
- It goes in the layer that needs it: in `Domain` beside the type when it states a domain rule, in `Application/<feature>/` when only the app asks it, such as `DetailsJob()`.
- Never make a member public only so that an extension can read it, unless callers may read it anyway.

## Services

A **service** is an interface for one cohesive set of operations, such as `IVideoProvider` or `IVault`. Where it is implemented is a detail. When the implementation reaches outside the app, the interface may be called a *port* and the implementation an *adapter*.

- Its interface goes in the layer that calls it, `Application`, in the feature's `Services/` folder, with the values it returns, such as `VideoDetails`. Its implementation goes in `Infrastructure`.
- A domain service holds a pure rule over several aggregates: it reaches nothing, as the handler loads and the domain service judges. It is rare, and Videomatic has none.
- Handlers are not services. Nothing calls them through an interface: the mediator runs them.
- **An aggregate never takes or calls a service.** A handler calls it and passes the result in.

## Names

- Commands end in `Command`, queries in `Query`, domain events in `Event`, integration events in `IntegrationEvent`, specifications in `Specification`.
- A name says what something represents. Avoid `Helper`, `Manager` and `Utility`.
- Use the words of `GLOSSARY.md`, and none it lists under _Avoid_.

## Comments

- Public types and members get an XML comment explaining why. Skip the obvious ones.
- Inside methods, comment only what isn't obvious.
- No commented-out code.

## Layout

One folder per **feature**, in each project. A feature may hold several aggregates, each with its own file, and shares the folders below. For `Videos`:

```
Domain/Videos/              Application/Videos/
  Video.cs                    Commands/
  Job.cs                      EventHandlers/
  Enumerations/               IntegrationEvents/
  Events/                     Queries/
  ValueObjects/               Services/
                              Specifications/
```

- `Services/` holds only the interfaces of services and the values they return. Background work is event handlers, in `EventHandlers/`.
- Each project registers itself in a `DependencyInjection` class, with a method such as `AddApplication`.
- Namespaces used throughout a project go in its `GlobalUsings.cs`.
- The API and the command line stay thin: they send what `Application` declares and use its response types.

### The `Worker`

The `Worker` project, next to `Api` and started by the AppHost, runs all background work: the lanes of [event handlers](domain-event-handlers.md#lanes), the publisher of saved events, the removal of old ones and the Vault check. It is the design; the app still runs this work inside the `Api`.

A failure in the `Worker`, such as on the graphics card, cannot take the API down, and while it is down the API still records everything.
