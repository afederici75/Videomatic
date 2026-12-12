namespace Videomatic.Domain.Videos.Events;

/// <summary>A Video was submitted again, so its Import is to start from the beginning.</summary>
public sealed record VideoImportRestartedEvent(VideoId VideoId, ProviderVideoId ProviderVideoId) : IDomainEvent;
