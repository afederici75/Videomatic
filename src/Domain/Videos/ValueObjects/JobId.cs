using System.Globalization;

namespace Videomatic.Domain.Videos.ValueObjects;

/// <summary>The database's number for a Job, typed so it cannot be mistaken for another number.</summary>
public readonly record struct JobId(int Value) : IStronglyTypedId<int>
{
    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
}
