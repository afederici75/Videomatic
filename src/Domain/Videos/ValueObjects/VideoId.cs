using System.Globalization;

namespace Videomatic.Domain.Videos.ValueObjects;

/// <summary>The database's number for a Video, typed so it cannot be mistaken for another number.</summary>
public readonly record struct VideoId(int Value) : IStronglyTypedId<int>
{
    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
}
