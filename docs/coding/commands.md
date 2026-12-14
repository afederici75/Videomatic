# Commands

A command is a request to change something. It is in the imperative (`SubmitVideo`), and it can be refused. A [domain event](domain-events.md) is the opposite: it reports what has already happened.

In Videomatic, `SubmitVideoCommand` is one: the person gives a YouTube ID or an address, and the library gets a new `Video`.

A command is one type, and everything it needs is **inside** it:

- The command itself: the inputs, and nothing else.
- Its `Validator`: whether the inputs are acceptable.
- Its `Handler`: the work. It loads the [aggregate](aggregates.md), asks it to change, and saves it.
- Its `Response`: what the caller gets back.

Read one file, and you know the whole feature.

```csharp
public sealed record SubmitVideoCommand(string Address) : ICommand<Result<SubmitVideoCommand.Response>>
{
    public sealed record Response(int Id, string Provider, string Address, string State)
    {
        internal static Response From(Video video) => new(
            video.Id.Value, video.ProviderVideoId.ProviderName, video.ProviderVideoId.ToAddress(), video.State.ToString());
    }

    internal sealed class Validator : AbstractValidator<SubmitVideoCommand>
    {
        public Validator() => RuleFor(command => command.Address).NamesAVideo();
    }

    internal sealed class Handler(
        IRepository<Video> videos, IReadRepository<Video> known, IVideoProvider provider, TimeProvider timeProvider)
        : ICommandHandler<SubmitVideoCommand, Result<Response>>
    {
        public async Task<Result<Response>> Handle(SubmitVideoCommand command, CancellationToken cancellationToken)
        {
            var providerVideoId = ProviderVideoId.Parse(command.Address);
            if (await known.AnyAsync(new VideoByProviderVideoIdSpecification(providerVideoId), cancellationToken))
            {
                return Result.Conflict(VideoMessages.AlreadyInLibrary);
            }

            var details = await provider.FetchDetailsAsync(providerVideoId, cancellationToken);
            if (!details.IsSuccessful())
            {
                return Result.Invalid(new ValidationError($"{VideoMessages.NotAdded} {details.RefusalMessage()}"));
            }

            var video = Video.Create(providerVideoId, timeProvider);
            await videos.AddAsync(video, cancellationToken);
            return Result.Created(Response.From(video));
        }
    }
}
```

Trimmed: the real handler keeps its dependencies in guarded fields, and tags its span.

A caller writes `SubmitVideoCommand.Response`. The `Validator` and the `Handler` are `internal`, since only the application runs them. The `Response` is public, since callers read it.

## A nested `Response` and OpenAPI

The API describes itself with OpenAPI, and the command line's client is generated from it. By default the schema is named after the type alone, so `SubmitVideoCommand.Response` becomes `Response`, and so does every other command's. They then collapse into one schema, silently.

The API therefore names a nested type after its outer one, `SubmitVideoCommandResponse`:

```csharp
builder.Services.AddOpenApi(options => options.CreateSchemaReferenceId = type =>
    type.Type.DeclaringType is { } outer && !type.Type.IsGenericType
        ? outer.Name + type.Type.Name
        : OpenApiOptions.CreateDefaultSchemaReferenceId(type));
```

The command line's client is told, operation by operation, which of our types each one returns, in `src/Cli/Client/videomatic.refitter`, so no second copy of a `Response` is generated:

```json
"responseTypeOverride": {
  "SubmitVideo": "SubmitVideoCommand.Response"
}
```

## Shape

- A `sealed record` named for what to do, in the imperative, ending in `Command`. Its inputs are constructor parameters.
- Takes IDs as plain numbers, which the handler wraps in [typed IDs](typed-ids.md).
- Returns `Result` when it has nothing to give back, `Result<Response>` when it has.
- A nested `public sealed record Response`, only if it returns something. It is never an aggregate, may carry more than the new ID, and gives IDs as plain numbers.
- A nested `internal sealed` `Handler`, which implements `ICommandHandler`.
- A nested `internal sealed` `Validator`, only if there are rules.
- Lives in `Commands/` under its feature's folder in `Application`.

No registration is written. The application scans its own assembly and finds every `Handler` and `Validator`, nested or not, and gives each its dependencies. A new command is one new file.

## What it returns

A command never throws for what a person can cause. It returns a `Result` that says what happened, and the caller turns it into an answer. See [failures](failures.md).

| Return | When | Example |
|---|---|---|
| `Result.Created(response)` | It made something new. | `SubmitVideoCommand` made a `Video`. |
| `Result.Success(response)` | It changed something and has something to say. | A command that renames a `Video` and returns it. |
| `Result.Success()` | It changed something, and there is nothing to say. Also when there was nothing to do. | A repeated command whose work is already done. |
| `Result.NotFound(message)` | What it names does not exist. | A `VideoId` nobody has. |
| `Result.Conflict(message)` | It exists already, or its state forbids the change. | `SubmitVideoCommand` for a `Video` already in the library. |
| `Result.Invalid(errors)` | The input is wrong in a way the person can fix. | The Provider has no details for that video. |
| `Result.Error(message)` | It could not do the work, and nothing the person gave was wrong. | The Provider or the Vault failed. |

The Validator's refusals come back as `Invalid` too, before the handler runs.

A failure nobody planned for is not returned. It is an exception, and it rises. See [failures](failures.md).

## Validator

The Validator checks whether the input is acceptable. It runs before the handler, so invalid input never reaches it, and the handler does not repeat its checks.

It takes what it needs in its constructor, such as an `IReadRepository` or a service, and may ask the database.

**One read for each fact.** The handler reads the aggregate it changes, and answers `NotFound` when there is none. The Validator does not check that it exists first: the handler must load it anyway, and could not trust the Validator's read, since another command may delete the row in between. The row would be read twice, and checked twice.

Reading by ID needs no [specification](specifications.md): `GetByIdAsync` does it. A specification is for any other question.

The Validator reads what the handler would not read. Not in Videomatic yet; a command that adds a `Video` to a `Playlist` loads the `Playlist`, which holds only the `VideoId`. Whether that `Video` exists is read once, by the Validator, and comes back as `Invalid`.

- It only reads. It changes nothing.
- It runs before the command's transaction, so another command may change the data after the check. A check that must hold, such as "no two `Video`s for one Provider ID", is also kept by a unique key in the database. See [failures](failures.md#refused-by-the-database-duplicateexception).

## Handler

The handler stays **thin**. It follows the same steps each time:

1. Load the aggregate, or return `Result.NotFound()`.
2. Ask the aggregate to change, by one of its methods.
3. Save it.
4. Return a `Result`.

Rules belong in the aggregate, not here.

- Reaches data through `IRepository` for what it changes and `IReadRepository` for what it only reads, with [specifications](specifications.md).
- Saves a new aggregate with `AddAsync` and a changed one with `UpdateAsync`. It never calls `SaveChangesAsync` or manages a transaction: a behavior gives each command one, kept only if the command succeeds.
- Never sends a command, and never publishes a domain event. The aggregate registers its events, and they go out with the save.

## Who sends a command

Only callers from outside: the API and the command line. A person types one, and waits for its `Result`.

Nothing inside the app sends one. Neither a handler nor a background worker builds a command and passes it to the mediator. When the app must do something itself, such as fetching a `Video`'s details, a [domain event handler](domain-event-handlers.md) does the step through a service, and then asks the aggregate to record it.

## More than one aggregate

A command changes **one** aggregate. Others follow from its domain events.

When two or more must change together or not at all, a service does it, called by the handler. The command's transaction covers what the service saves. The service starts and commits nothing. Videomatic has no such command yet.
