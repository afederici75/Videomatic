namespace Videomatic.Domain.Videos.Events;

/// <summary>A Video's audio is on disk.</summary>
public sealed record AudioDownloadedEvent(VideoId VideoId, ProviderVideoId ProviderVideoId) : IDomainEvent;
