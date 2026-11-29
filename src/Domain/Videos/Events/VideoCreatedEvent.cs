namespace Videomatic.Domain.Videos.Events;

/// <summary>A new Video, carried whole because it has no ID until it is saved.</summary>
public sealed record VideoCreatedEvent(Video Video) : IDomainEvent;
