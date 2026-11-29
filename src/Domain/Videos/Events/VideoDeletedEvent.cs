namespace Videomatic.Domain.Videos.Events;

/// <summary>A Video's Delete has finished. It carries the Video, to read what it was.</summary>
public sealed record VideoDeletedEvent(Video Video) : IDomainEvent;
