namespace Videomatic.Domain.Videos.Events;

/// <summary>An attempt at a Job has started.</summary>
public sealed record JobClaimedEvent(VideoId VideoId, ProviderVideoId ProviderVideoId, JobId JobId)
    : IDomainEvent;
