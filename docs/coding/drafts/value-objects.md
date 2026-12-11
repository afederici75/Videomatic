# Value objects

> **Draft.** Still being reworked. Follow it until a better version replaces it.

A value object has no identity: two with the same values are the same. Make one for any idea with rules of its own, instead of passing a bare string or number.

```csharp
public sealed record Money
{
    public Money(decimal amount, string currency)
    {
        if (amount < 0)
        {
            throw new DomainException("The amount given is negative.");
        }

        var code = currency?.Trim().ToUpperInvariant() ?? string.Empty;
        if (code.Length != CurrencyCodeLength)
        {
            throw new DomainException("The currency given is not a three-letter code.");
        }

        Amount = amount;
        Currency = code;
    }

    public decimal Amount { get; }

    public string Currency { get; }

    public Money Add(Money other) => other.Currency == Currency
        ? new Money(Amount + other.Amount, Currency)
        : throw new DomainException("The amounts given to Add are in different currencies.");

    private const int CurrencyCodeLength = 3;
}
```

## Shape

- A sealed record with a written constructor and get-only properties.
- Not a positional record such as `record Money(decimal Amount, string Currency)`. Its properties can be changed with `with`, which skips the constructor's checks.
- The constructor trims text, checks everything and throws a `DomainException`. No invalid one can exist.
- Takes no services.
- No factory besides parsing.

## Equality

- A record compares all its properties, so write nothing.
- To compare only some, write `Equals` and `GetHashCode` in the record. `==` then uses them.
- A list or array inside a record is compared by reference, so one that holds any needs them too.

```csharp
public bool Equals(Product? other) => other is not null && Code == other.Code;

public override int GetHashCode() => Code.GetHashCode();
```

With a list:

```csharp
public sealed record OrderTags
{
    public OrderTags(IEnumerable<string> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        Values = [.. values];
    }

    public IReadOnlyList<string> Values { get; }

    public bool Equals(OrderTags? other) => other is not null && Values.SequenceEqual(other.Values);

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

Keep the type to its basics: the constructor, equality, parsing, and operations such as `Money.Add`.

- A method on the type uses only the object's own values and its arguments, changes nothing, and returns a new value of the same type.
- Formatting, conversion to another type and other utility methods are extension methods, in a class of their own such as `MoneyExtensions`, in `ValueObjects/`. A new conversion then leaves the type alone.
- No `ToString()` override. Text the program needs is an extension method too.

```csharp
public static class MoneyExtensions
{
    public static string ToDisplayText(this Money money) =>
        string.Create(CultureInfo.InvariantCulture, $"{money.Amount:N2} {money.Currency}");
}
```

## Parsing

Text that may be wrong is read with `TryParse`. `Parse` is for text already validated.

```csharp
public static bool TryParse(string? text, [NotNullWhen(true)] out OrderNumber? number) { ... }

public static OrderNumber Parse(string? text) => TryParse(text, out var number)
    ? number
    : throw new DomainException("The text given is not an order number.");
```

How one is saved is in [persistence](persistence.md).
