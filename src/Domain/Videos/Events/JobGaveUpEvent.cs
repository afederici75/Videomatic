namespace Videomatic.Domain.Videos.Events;

/// <summary>A Job will not be tried again.</summary>
public sealed record JobGaveUpEvent(VideoId VideoId, ProviderVideoId ProviderVideoId, JobId JobId)
    : IDomainEvent;
