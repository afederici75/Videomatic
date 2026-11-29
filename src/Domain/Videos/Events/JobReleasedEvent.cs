namespace Videomatic.Domain.Videos.Events;

/// <summary>A Job's attempt was handed back unused.</summary>
public sealed record JobReleasedEvent(VideoId VideoId, JobKind Kind) : IDomainEvent;
