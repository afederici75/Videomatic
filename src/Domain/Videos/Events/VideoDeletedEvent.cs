namespace Videomatic.Domain.Videos.Events;

/// <summary>
/// A Video's Delete has finished. It says which video it was and where its note was, which a new
/// submission would forget.
/// </summary>
public sealed record VideoDeletedEvent(VideoId VideoId, ProviderVideoId ProviderVideoId, NoteLocation? NoteLocation)
    : IDomainEvent;
