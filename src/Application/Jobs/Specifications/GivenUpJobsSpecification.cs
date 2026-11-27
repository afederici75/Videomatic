namespace Videomatic.Application.Jobs.Specifications;

/// <summary>The Jobs that gave up: all of them, or those of some Videos.</summary>
internal sealed class GivenUpJobsSpecification : Specification<Job>
{
    public GivenUpJobsSpecification(IReadOnlyCollection<VideoId>? videoIds = null)
    {
        Query.Where(job => job.State == JobState.Failed).OrderBy(job => job.Id);
        if (videoIds is not null)
        {
            var ids = videoIds.ToList();
            Query.Where(job => ids.Contains(job.VideoId));
        }
    }
}
