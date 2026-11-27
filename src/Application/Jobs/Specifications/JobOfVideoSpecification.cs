namespace Videomatic.Application.Jobs.Specifications;

/// <summary>A Video's Job of one kind, of which it has at most one.</summary>
internal sealed class JobOfVideoSpecification : Specification<Job>, ISingleResultSpecification<Job>
{
    public JobOfVideoSpecification(VideoId videoId, string command) =>
        Query.Where(job => job.VideoId == videoId && job.Command == command);
}
