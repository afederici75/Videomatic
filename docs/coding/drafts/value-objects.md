# Value objects

> **Draft.** Still being reworked. Follow it until a better version replaces it.

A value object is an idea with rules of its own, and **no identity**: two with the same values are the same. It never changes; it is replaced.

In Videomatic, `JobProgress` is one: how far a `Job` has got, in percent, and what it is doing. Progress of 40 with the message "Downloading" is the same progress wherever it appears.

Make one for any idea with rules, instead of passing a bare string or number. A `NoteLocation` cannot start with `/`; a bare `string` can be anything.

```csharp
public sealed record JobProgress
{
    public const int Nothing = 0;
    public const int Everything = 100;

    public JobProgress(int percent, string message)
    {
        if (percent is < Nothing or > Everything)
        {
            throw new DomainException("The progress given is not a percentage from 0 to 100.");
        }

        if (message is null)
        {
            throw new DomainException("A progress cannot be created without a message, and none was given.");
        }

        Percent = percent;
        Message = message.Trim();
    }

    public int Percent { get; }

    public string Message { get; }
}
```

## Value object, entity or ID

| Kind | Example | What tells it apart |
|---|---|---|
| Value object | `JobProgress`, `NoteLocation` | Its values are all it is. |
| [Entity](entities.md) | `Job` | An identity. It stays the same one while its values change. |
| [Typed ID](typed-ids.md) | `VideoId` | A value object that only names an entity or aggregate. |

## Shape

- A `sealed record` with a written constructor and get-only properties.
- Not a positional record such as `record JobProgress(int Percent, string Message)`. It makes its properties settable by `with`, and `with` never runs the constructor:

  ```csharp
  var progress = new JobProgress(40, "Downloading");
  var broken = progress with { Percent = 500 };   // compiles, and skips the check for 0 to 100
  ```

  With a written constructor and get-only properties, that line does not compile.
- The constructor trims text, checks everything and throws a `DomainException`. **No invalid one can exist.**
- Takes no services.
- No factory besides parsing.
- Lives in the `ValueObjects/` folder of its aggregate.

## Equality

A record compares all its properties, so write nothing.

To compare only some, write `Equals` and `GetHashCode` in the record. `==` then uses them.

A list or array inside a record is compared by reference, so a record that holds one needs them too. Not in Videomatic yet; this is how:

```csharp
public sealed record Tags
{
    public Tags(IEnumerable<string> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        Values = [.. values];
    }

    public IReadOnlyList<string> Values { get; }

    public bool Equals(Tags? other) => other is not null && Values.SequenceEqual(other.Values);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var value in Values)
        {
            hash.Add(value);
        }

        return hash.ToHashCode();
    }
}
```

## Methods

Keep the type to its basics: the constructor, equality, parsing, and operations that return a new value, such as adding two amounts of money.

- A method on the type uses only the object's own values and its arguments, changes nothing, and returns a new value of the same type.
- Formatting, conversion to another type and other utility methods are **extension methods**, in a class of their own such as `ProviderVideoIdExtensions`, in `ValueObjects/`. A new conversion then leaves the type alone.
- No `ToString()` override. Text the program needs is an extension method too. The one exception is a [typed ID](typed-ids.md).

```csharp
public static class ProviderVideoIdExtensions
{
    public static string ToAddress(this ProviderVideoId id) => $"https://www.youtube.com/watch?v={id.Value}";
}
```

## Parsing

Text that may be wrong is read with `TryParse`. `Parse` is for text already validated.

`ProviderVideoId` reads what a person pastes, an ID or any address of a video, so that no client has to:

```csharp
public static bool TryParse(string? text, [NotNullWhen(true)] out ProviderVideoId? providerVideoId) { ... }

public static ProviderVideoId Parse(string? text) => TryParse(text, out var providerVideoId)
    ? providerVideoId
    : throw new DomainException("The text given names no video.");
```

How one is saved is in [persistence](persistence.md).
