namespace Videomatic.Application.Videos.Queries;

/// <summary>A Video and how its Jobs are going.</summary>
/// <param name="Title">What its note says; unknown while it has no readable note.</param>
/// <param name="Reason">Why it failed, or why it waits.</param>
public sealed record GetVideoResponse(
    VideoId Id,
    string Provider,
    string ProviderVideoId,
    string Address,
    string? Title,
    string State,
    string? Reason,
    IReadOnlyList<VideoJobItem> Jobs);
