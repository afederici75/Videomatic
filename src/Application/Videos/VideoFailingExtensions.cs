namespace Videomatic.Application.Videos;

/// <summary>What the handler that fails a Video asks of it.</summary>
internal static class VideoFailingExtensions
{
    /// <summary>
    /// Whether the Video's Import stopped at that Job and is not yet Failed. A Video submitted again since,
    /// Failed already, or being Deleted, is not.
    /// </summary>
    public static bool ImportStoppedAt(this Video video, JobId jobId) =>
        video.State is VideoState.Submitted or VideoState.DetailsFetched or VideoState.AudioDownloaded
        && video.Jobs.Any(job => job.Id == jobId && job.State == JobState.Failed);
}
