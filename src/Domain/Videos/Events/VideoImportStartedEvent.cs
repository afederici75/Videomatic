namespace Videomatic.Domain.Videos.Events;

/// <summary>The Import of a Video is to start from the beginning, as the Video is new or was submitted again.</summary>
public sealed record VideoImportStartedEvent(VideoId VideoId, ProviderVideoId ProviderVideoId) : IDomainEvent;
