namespace Videomatic.Infrastructure.Queue;

/// <summary>What a worker holds of a Job it claimed.</summary>
internal sealed record ClaimedJob(
    JobId JobId, Guid LeaseToken, VideoId VideoId, string Command, int Attempt, string? TraceParent);
