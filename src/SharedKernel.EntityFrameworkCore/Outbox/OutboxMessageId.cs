using System.Globalization;

namespace Videomatic.SharedKernel.EntityFrameworkCore.Outbox;

/// <summary>The database's number for a saved event, which also puts the events in order.</summary>
internal readonly record struct OutboxMessageId(int Value) : IStronglyTypedId<int>
{
    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
}
