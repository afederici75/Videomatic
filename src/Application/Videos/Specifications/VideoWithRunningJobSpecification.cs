namespace Videomatic.Application.Videos.Specifications;

/// <summary>The Video whose Job of that kind is Running. A lane runs one at a time, so there is at most one.</summary>
internal sealed class VideoWithRunningJobSpecification : SingleResultSpecification<Video>
{
    public VideoWithRunningJobSpecification(JobKind kind) => Query
        .Where(video => video.Jobs.Any(job => job.Kind == kind && job.State == JobState.Running));
}
