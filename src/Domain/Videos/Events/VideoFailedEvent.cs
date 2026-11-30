namespace Videomatic.Domain.Videos.Events;

/// <summary>A Video's Import stopped on its own.</summary>
public sealed record VideoFailedEvent(VideoId VideoId, ProviderVideoId ProviderVideoId) : IDomainEvent;
