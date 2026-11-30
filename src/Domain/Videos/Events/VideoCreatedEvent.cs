namespace Videomatic.Domain.Videos.Events;

/// <summary>A new Video was made.</summary>
public sealed record VideoCreatedEvent(VideoId VideoId, ProviderVideoId ProviderVideoId) : IDomainEvent;
