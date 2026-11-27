namespace Videomatic.Infrastructure.Queue;

internal static class HeldJobExtensions
{
    /// <summary>The claimed Job, only while it is still held under that claim.</summary>
    public static IQueryable<Job> HeldAs(this IQueryable<Job> jobs, ClaimedJob claimed) =>
        jobs.Where(job => job.Id == claimed.JobId && job.LeaseToken == claimed.LeaseToken);
}
