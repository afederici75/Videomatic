namespace Videomatic.Infrastructure.Outbox;

/// <summary>The database's number for an outbox row, which is also the order of delivery.</summary>
internal readonly record struct OutboxMessageId(int Value) : IStronglyTypedId<int>;
