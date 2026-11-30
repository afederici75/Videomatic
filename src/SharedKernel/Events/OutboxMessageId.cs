using System.Globalization;

namespace Videomatic.SharedKernel.Events;

/// <summary>The database's number for a saved event, which also puts the events in order.</summary>
public readonly record struct OutboxMessageId(int Value) : IStronglyTypedId<int>
{
    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
}
