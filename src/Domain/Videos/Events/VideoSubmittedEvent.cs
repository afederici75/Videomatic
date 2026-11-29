namespace Videomatic.Domain.Videos.Events;

/// <summary>A Video's Import is to start from the beginning.</summary>
public sealed record VideoSubmittedEvent(VideoId VideoId) : IDomainEvent, IRehydratableDomainEvent<Video>
{
    public IDomainEvent RehydrateFromEntity(Video video) => this with { VideoId = video.Id };
}
