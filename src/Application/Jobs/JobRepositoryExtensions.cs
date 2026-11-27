using Videomatic.Application.Jobs.Specifications;

namespace Videomatic.Application.Jobs;

internal static class JobRepositoryExtensions
{
    /// <summary>
    /// Starts over the Jobs of these Videos that gave up. Done together with submitting the Videos again,
    /// so that nothing of the failure shows afterwards, and no event still waiting can act on it.
    /// </summary>
    public static async Task RestartGivenUp(
        this IRepository<Job> jobs,
        IReadOnlyCollection<VideoId> videoIds,
        DateTime now,
        CancellationToken cancellationToken)
    {
        var givenUp = await jobs.ListAsync(new GivenUpJobsSpecification(videoIds), cancellationToken);
        foreach (var job in givenUp)
        {
            job.Restart(now);
        }

        await jobs.UpdateRangeAsync(givenUp, cancellationToken);
    }
}
