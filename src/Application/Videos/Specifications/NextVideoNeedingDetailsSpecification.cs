namespace Videomatic.Application.Videos.Specifications;

/// <summary>The Video that has waited longest for its details and may be tried now.</summary>
internal sealed class NextVideoNeedingDetailsSpecification : SingleResultSpecification<Video>
{
    public NextVideoNeedingDetailsSpecification(DateTimeOffset now) => Query
        .Where(video => video.State == VideoState.Submitted
            && video.Jobs.Any(job => job.Kind == JobKind.Details
                && job.State == JobState.Waiting
                && job.EarliestStart <= now))
        .OrderBy(video => video.Jobs.Where(job => job.Kind == JobKind.Details).Min(job => job.EarliestStart))
        .ThenBy(video => video.Id)
        .Take(1);
}
