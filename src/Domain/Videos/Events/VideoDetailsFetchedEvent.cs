namespace Videomatic.Domain.Videos.Events;

/// <summary>A Video's details are in its Video note.</summary>
public sealed record VideoDetailsFetchedEvent(VideoId VideoId, ProviderVideoId ProviderVideoId) : IDomainEvent;
