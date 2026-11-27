namespace Videomatic.Domain.Jobs.Events;

/// <summary>A Job will not be tried again.</summary>
public sealed record JobGaveUpEvent(JobId JobId, VideoId VideoId) : IDomainEvent;
