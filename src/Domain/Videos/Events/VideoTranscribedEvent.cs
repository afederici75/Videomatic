namespace Videomatic.Domain.Videos.Events;

/// <summary>A Video's Transcript is in its Video note.</summary>
public sealed record VideoTranscribedEvent(VideoId VideoId, ProviderVideoId ProviderVideoId) : IDomainEvent;
