namespace Videomatic.Domain.Videos.Events;

/// <summary>A Video's Import is to start from the beginning.</summary>
public sealed record VideoSubmittedEvent(VideoId VideoId) : IRehydratableEvent
{
    public IDomainEvent Rehydrate(IAggregateRoot saved) => this with { VideoId = ((Video)saved).Id };
}
