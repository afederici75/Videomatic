namespace Videomatic.Application.Videos.Specifications;

/// <summary>The Video that has waited longest for its Job of that kind, and may have it tried now.</summary>
internal sealed class NextVideoWaitingForJobSpecification : SingleResultSpecification<Video>
{
    public NextVideoWaitingForJobSpecification(JobKind kind, DateTimeOffset now)
    {
        var state = Video.StateCallingFor(kind);
        Query
            .Where(video => video.State == state
                && video.Jobs.Any(job => job.Kind == kind
                    && job.State == JobState.Waiting
                    && job.EarliestStart <= now))
            .OrderBy(video => video.Jobs.Where(job => job.Kind == kind).Min(job => job.EarliestStart))
            .ThenBy(video => video.Id)
            .Take(1);
    }
}
