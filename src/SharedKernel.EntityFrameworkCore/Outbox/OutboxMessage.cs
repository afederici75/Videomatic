using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Videomatic.SharedKernel.EntityFrameworkCore.Outbox;

/// <summary>An event saved with the change that raised it, for the app to publish.</summary>
[DebuggerDisplay("{Type} {Data}")]
internal sealed class OutboxMessage : Entity<OutboxMessageId>
{
    /// <summary>The name of the event's class.</summary>
    public string Type { get; private set; } = null!;

    /// <summary>What the event holds, as JSON.</summary>
    public string Data { get; private set; } = null!;

    public static OutboxMessage Create(IDomainEvent domainEvent)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        var type = domainEvent.GetType();
        return new OutboxMessage { Type = type.Name, Data = JsonSerializer.Serialize(domainEvent, type, Json) };
    }

    // Names rather than numbers, as in the rest of the database.
    private static readonly JsonSerializerOptions Json = new()
    {
        Converters = { new StronglyTypedIdJsonConverterFactory(), new JsonStringEnumConverter() },
    };

    // Required by Entity Framework.
    private OutboxMessage()
    {
    }
}
