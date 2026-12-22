namespace Videomatic.Application.Videos;

/// <summary>Finds the Job of a Video that a handler is about.</summary>
internal static class JobExtensions
{
    /// <summary>The Job of the kind, or null if there is none, as for a Video whose Delete has finished.</summary>
    public static Job? OfKind(this IEnumerable<Job> jobs, JobKind kind) =>
        jobs.SingleOrDefault(job => job.Kind == kind);

    /// <summary>The Video's details Job, or null if it has none.</summary>
    public static Job? DetailsJob(this Video video) => video.Jobs.OfKind(JobKind.Details);

    /// <summary>The Video's download Job, or null if it has none.</summary>
    public static Job? DownloadJob(this Video video) => video.Jobs.OfKind(JobKind.Download);
}
