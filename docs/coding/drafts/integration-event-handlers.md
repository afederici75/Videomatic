# Integration event handlers

> **Draft.** Still being reworked. Follow it until a better version replaces it.

An integration event handler **reacts to another system**. An [integration event](../integration-events.md) arrives with plain values, and the handler turns it into a change to one of our [aggregates](../aggregates.md).

It is a [domain event handler](../domain-event-handlers.md) whose event comes from outside. Everything said there holds here too: its shape, that it never sends a command, that it does one thing, that it is safe to run twice, and what to do when the work cannot be done.

Videomatic receives no integration events yet. This is how the first one will look. Suppose another tool tells us that the Provider has taken a video down:

```csharp
/// <summary>Received: the Provider has taken a video down.</summary>
public sealed record VideoRemovedAtProviderIntegrationEvent(
    string Provider, string ProviderVideoId, DateTimeOffset OccurredAt)
    : IIntegrationEvent;
```

And a handler starts deleting our copy:

```csharp
internal sealed class DeleteRemovedVideoHandler(
    IRepository<Video> videos, TimeProvider timeProvider, ILogger<DeleteRemovedVideoHandler> logger)
    : IIntegrationEventHandler<VideoRemovedAtProviderIntegrationEvent>
{
    public async Task Handle(VideoRemovedAtProviderIntegrationEvent integrationEvent, CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<Provider>(integrationEvent.Provider, ignoreCase: true, out var provider))
        {
            // Not one we know. Throwing would only bring the same message back.
            logger.LogUnknownProvider(integrationEvent.Provider);
            return;
        }

        var providerVideoId = new ProviderVideoId(provider, integrationEvent.ProviderVideoId);
        var video = await videos.FirstOrDefaultAsync(
            new VideoByProviderVideoIdSpecification(providerVideoId), cancellationToken);
        if (video is null or { State: VideoState.Deleting })
        {
            // We never had it, or an earlier run already started.
            return;
        }

        video.Deleting(timeProvider);
        await videos.UpdateAsync(video, cancellationToken);
    }
}
```

A repeat finds the `Video` already `Deleting`, and does nothing.

## Rules

- Implements `IIntegrationEventHandler<TEvent>`, which is a domain event handler for an event that arrived from outside.
- In the **application layer**, like every handler, in `Application/<feature>/IntegrationEvents/`: the feature whose aggregate it changes, and the folder that holds the events themselves. This one is in `Application/Videos/IntegrationEvents/`, so one look at a feature's folders shows whether it talks to other systems.
- Uses only the plain values in the event, **never the sender's types**. It builds ours at the top, as above: the `ProviderVideoId` from two texts.
- A value it cannot read, such as a Provider we do not know, is logged and returned from normally. A throw would only bring the same message back, again and again.
- A message may arrive more than once. A repeat returns normally.
