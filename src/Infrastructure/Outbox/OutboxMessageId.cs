using System.Text.Json.Serialization;

namespace Videomatic.Infrastructure.Outbox;

/// <summary>The database's number for an outbox row, which is also the order of delivery.</summary>
[JsonConverter(typeof(StronglyTypedIdJsonConverter<OutboxMessageId>))]
internal readonly record struct OutboxMessageId(int Value) : IStronglyTypedId<int>;
