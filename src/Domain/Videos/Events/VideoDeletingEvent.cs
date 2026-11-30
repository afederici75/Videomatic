namespace Videomatic.Domain.Videos.Events;

/// <summary>A Video's Delete is under way.</summary>
public sealed record VideoDeletingEvent(VideoId VideoId, ProviderVideoId ProviderVideoId) : IDomainEvent;
