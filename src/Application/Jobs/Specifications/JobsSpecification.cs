namespace Videomatic.Application.Jobs.Specifications;

/// <summary>Jobs oldest first, for reading only: all of them, or one Video's.</summary>
internal sealed class JobsSpecification : Specification<Job>
{
    public JobsSpecification(VideoId? videoId = null)
    {
        if (videoId is { } id)
        {
            Query.Where(job => job.VideoId == id);
        }

        Query.OrderBy(job => job.Id).AsNoTracking();
    }
}
