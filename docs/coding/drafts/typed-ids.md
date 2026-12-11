# Typed IDs

> **Draft.** Still being reworked. Follow it until a better version replaces it.

An ID has a type of its own, so one kind cannot be passed where another is expected.

```csharp
/// <summary>The database's number for an Order, typed so it cannot be mistaken for another number.</summary>
public readonly record struct OrderId(int Value) : IStronglyTypedId<int>
{
    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
}
```

## Rules

- A `readonly record struct` that implements `IStronglyTypedId`.
- The database assigns it, as an integer.
- One for each aggregate and child entity, named after it, in its `ValueObjects/` folder.
- No serialization attributes. Whatever writes or reads JSON registers the shared kernel's converter in its options, so that an ID travels as a number.
- Prints as its number, so that logs and messages read right. No other type overrides `ToString()`.
- No implicit conversion to or from the number.
- Used everywhere in the app, including commands, queries and responses. Only [integration events](integration-events.md) carry the plain number.
- Saved as the number by a [convention](persistence.md), with nothing to configure for each property.
