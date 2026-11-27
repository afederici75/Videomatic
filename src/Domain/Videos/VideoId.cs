namespace Videomatic.Domain.Videos;

/// <summary>The database's number for a Video, typed so it cannot be mistaken for another number.</summary>
public readonly record struct VideoId(int Value);
