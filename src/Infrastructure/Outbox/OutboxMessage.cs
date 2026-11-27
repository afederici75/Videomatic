using System.Text.Json;

namespace Videomatic.Infrastructure.Outbox;

/// <summary>An event waiting to be delivered, saved with the change that raised it.</summary>
internal sealed class OutboxMessage : Entity<OutboxMessageId>
{
    private static readonly Dictionary<string, Type> EventTypes = typeof(Video).Assembly.GetTypes()
        .Where(type => type is { IsAbstract: false, IsInterface: false } && type.IsAssignableTo(typeof(IDomainEvent)))
        .ToDictionary(type => type.Name);

    private OutboxMessage()
    {
    }

    /// <summary>The class name of the event.</summary>
    public string Type { get; private set; } = null!;

    public string Data { get; private set; } = null!;

    /// <summary>The trace the change belonged to, which its handlers carry on.</summary>
    public string? TraceParent { get; private set; }

    public DateTime? DeliveredOn { get; private set; }

    public static OutboxMessage Create(IDomainEvent domainEvent, string? traceParent) => new()
    {
        Type = domainEvent.GetType().Name,
        Data = JsonSerializer.Serialize(domainEvent, domainEvent.GetType()),
        TraceParent = traceParent,
    };

    /// <exception cref="InvalidOperationException">No event goes by the row's name.</exception>
    public IDomainEvent Read()
    {
        var type = EventTypes.GetValueOrDefault(Type)
            ?? throw new InvalidOperationException($"No event is called {Type}.");
        return (IDomainEvent)JsonSerializer.Deserialize(Data, type)!;
    }

    public void Deliver(DateTime now) => DeliveredOn = now;
}
