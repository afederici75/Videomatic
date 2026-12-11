# Integration events

An integration event tells **another system** what happened. A [domain event](domain-events.md) tells our own app. They look alike, but they are for different readers:

| | Domain event | Integration event |
|---|---|---|
| Read by | Our own handlers, in this app | Other systems, which we do not control |
| Holds | Our types: `VideoId`, value objects | Plain values only: numbers and text |
| Changes | With our code | Almost never: it is a **public contract** |

Videomatic sends and receives none yet. This is how the first one will look, so that its first slice does not have to invent it.

In Videomatic, one would tell another tool that a `Video`'s Transcript is ready:

```csharp
/// <summary>Sent: a Video's Transcript is ready, for whatever reads it.</summary>
public sealed record VideoTranscribedIntegrationEvent(
    int VideoId, string Provider, string ProviderVideoId, DateTimeOffset OccurredAt)
    : IIntegrationEvent;
```

A domain event would carry a `VideoId` and a `ProviderVideoId`. This one carries the plain `int`, and the Provider's name and ID as text, because the other system has none of our types.

## Rules

- A `public sealed record` that implements `IIntegrationEvent`.
- Named in the **past tense**, ending in `IntegrationEvent`.
- In `Application/<feature>/IntegrationEvents/`, under the feature it is about. The [handlers](drafts/integration-event-handlers.md) of the ones we receive go in the same folder.
- **Plain values only**: no value objects, no typed IDs, no aggregates. Another system cannot read them.
- Says when it happened, as `OccurredAt`.

## A public contract

Other systems read it, and we cannot change them. So:

- Add only **optional properties with a default**. A reader that does not know the new property still works.
- A change that would break a reader, such as renaming or removing a property, is a **new event**, and the old one is kept until nobody reads it.

A domain event may change with our code. An integration event may not.

## Sending

An integration event we send is always triggered by a domain event. Its [handler](domain-event-handlers.md) publishes it, and nothing else does:

```csharp
internal sealed class PublishVideoTranscribedHandler(IIntegrationEventsPublisher publisher, TimeProvider timeProvider)
    : IDomainEventHandler<VideoTranscribedEvent>
{
    public async Task Handle(VideoTranscribedEvent domainEvent, CancellationToken cancellationToken)
    {
        var integrationEvent = new VideoTranscribedIntegrationEvent(
            domainEvent.VideoId.Value,
            domainEvent.ProviderVideoId.ProviderName,
            domainEvent.ProviderVideoId.Value,
            timeProvider.GetUtcNow());
        await publisher.PublishIntegrationEventsAsync([integrationEvent], cancellationToken);
    }
}
```

The handler is where our types become plain ones. A domain event does not say when it happened, so the handler reads the clock.

- `IIntegrationEventsPublisher` writes the event to the message bus. Handlers do not use the broker's own library.
- The domain event is already saved, so a publish that fails is tried again by running the handler again. **A reader may get an event twice**, and must cope. See [safe to run twice](domain-event-handlers.md#safe-to-run-twice).

## Receiving

An event from another system is handled by an [integration event handler](drafts/integration-event-handlers.md).
