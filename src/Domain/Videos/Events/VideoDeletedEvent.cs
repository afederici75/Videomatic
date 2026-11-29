namespace Videomatic.Domain.Videos.Events;

/// <summary>A Video's Delete has finished.</summary>
public sealed record VideoDeletedEvent(VideoId VideoId) : IDomainEvent;
