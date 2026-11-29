namespace Videomatic.Domain.Videos.Events;

/// <summary>An attempt at a Job failed, and the Job waits for another.</summary>
public sealed record JobAttemptFailedEvent(VideoId VideoId, JobKind Kind) : IDomainEvent;
