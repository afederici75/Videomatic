namespace Videomatic.Domain.Videos.Events;

/// <summary>
/// A Video's Import is to start from the beginning. It carries the Video itself, as a new one has no ID
/// until it is saved.
/// </summary>
public sealed record VideoSubmittedEvent(Video Video) : IDomainEvent;
