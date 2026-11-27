namespace Videomatic.Application.Videos;

/// <summary>What the Provider says about a video, which is kept only in its Video note.</summary>
public sealed record VideoDetails(string Title, string? Channel, DateOnly? Uploaded, TimeSpan? Duration);
