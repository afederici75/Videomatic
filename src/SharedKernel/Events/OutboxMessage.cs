using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Videomatic.SharedKernel.Events;

/// <summary>An event saved with the change that raised it, for the app to publish.</summary>
[DebuggerDisplay("{Type} {Status} {Data}")]
public sealed class OutboxMessage : Entity<OutboxMessageId>
{
    /// <summary>The name of the event's class.</summary>
    public string Type { get; private set; } = null!;

    /// <summary>What the event holds, as JSON.</summary>
    public string Data { get; private set; } = null!;

    /// <summary>
    /// The span the event was saved in, as a W3C trace parent, so that publishing it carries on that trace.
    /// Null if it was saved outside any.
    /// </summary>
    public string? TraceParent { get; private set; }

    public OutboxMessageStatus Status { get; private set; }

    /// <summary>How many attempts to publish it have failed.</summary>
    public int AttemptCount { get; private set; }

    /// <summary>Why the last attempt failed. Null once the event is published.</summary>
    public string? Error { get; private set; }

    /// <summary>
    /// When the event may first be handled, or handled again after a failed attempt. A row that is Waiting or
    /// Failed is read once this has passed.
    /// </summary>
    public DateTimeOffset DueOn { get; private set; }

    /// <summary>
    /// Until when a reader holds the event, so that no other takes it. Past, the reader is taken to have died
    /// and the event is read again. Null when no one holds it.
    /// </summary>
    public DateTimeOffset? ClaimedUntil { get; private set; }

    /// <summary>When the event was published. Null until it is.</summary>
    public DateTimeOffset? ProcessedTimestamp { get; private set; }

    public static OutboxMessage Create(IDomainEvent domainEvent, DateTimeOffset dueOn)
    {
        ArgumentNullException.ThrowIfNull(domainEvent);
        var type = domainEvent.GetType();
        return new OutboxMessage
        {
            Type = type.Name,
            Data = JsonSerializer.Serialize(domainEvent, type, Json),
            TraceParent = Activity.Current?.Id,
            DueOn = dueOn,
        };
    }

    /// <summary>The event as it was saved.</summary>
    /// <exception cref="InvalidOperationException">
    /// No event type, or more than one, has the saved name, or the saved data is no event.
    /// </exception>
    /// <exception cref="JsonException">The saved data lacks something the event now needs.</exception>
    internal IDomainEvent ToDomainEvent() =>
        JsonSerializer.Deserialize(Data, EventTypes.GetOrAdd(Type, FindEventType), Json) as IDomainEvent
            ?? throw new InvalidOperationException($"The saved {Type} holds no event.");

    /// <summary>The event's handlers have done their work.</summary>
    internal void Succeed(TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        Status = OutboxMessageStatus.Succeeded;
        ProcessedTimestamp = timeProvider.GetUtcNow();
        ClaimedUntil = null;
        Error = null;
    }

    /// <summary>
    /// The handlers ran, and the work is to be tried again at the given time, which is no failed attempt. The
    /// event is handed out again then.
    /// </summary>
    internal void HandAgain(DateTimeOffset dueOn)
    {
        Status = OutboxMessageStatus.Waiting;
        DueOn = dueOn;
        ClaimedUntil = null;
        Error = null;
        ProcessedTimestamp = null;
    }

    /// <summary>The reader lets go of the event, as the app shuts down. It is read again at once, and no attempt is used.</summary>
    internal void Release() => ClaimedUntil = null;

    /// <summary>
    /// An attempt failed. The event waits for another, which is due at the given time, or is given up after
    /// the last.
    /// </summary>
    internal void Fail(Exception exception, int maxAttempts, DateTimeOffset nextAttemptDueOn)
    {
        ArgumentNullException.ThrowIfNull(exception);
        AttemptCount++;
        DueOn = nextAttemptDueOn;
        ClaimedUntil = null;
        // The innermost, as the one around it may only say that something failed, such as a save.
        Error = exception.GetBaseException().Message;
        // The attempt may have marked it published before failing to save that.
        ProcessedTimestamp = null;
        Status = AttemptCount >= maxAttempts ? OutboxMessageStatus.Dead : OutboxMessageStatus.Failed;
    }

    // Names rather than numbers, as in the rest of the database. An event that has changed since it was
    // saved is refused, so that no handler is given one with something missing.
    private static readonly JsonSerializerOptions Json = new()
    {
        Converters = { new StronglyTypedIdJsonConverterFactory(), new JsonStringEnumConverter() },
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    private static readonly ConcurrentDictionary<string, System.Type> EventTypes = new();

    // Only an assembly that uses this one can hold an event.
    private static System.Type FindEventType(string name)
    {
        var kernel = typeof(IDomainEvent).Assembly.GetName().Name;
        var found = AppDomain.CurrentDomain.GetAssemblies()
            .Where(assembly => assembly.GetReferencedAssemblies().Any(used => used.Name == kernel))
            .SelectMany(assembly => assembly.GetTypes())
            .Where(type => type.Name == name && type.IsAssignableTo(typeof(IDomainEvent)))
            .ToList();
        return found.Count == 1
            ? found[0]
            : throw new InvalidOperationException(
                $"A saved event is named {name}, and {found.Count} event types have that name, not 1.");
    }

    // Required by Entity Framework.
    private OutboxMessage()
    {
    }
}
