namespace Videomatic.Application.Videos;

internal static class VideoExtensions
{
    /// <summary>
    /// Why the Video failed, or why its Import waits after an attempt that did not succeed. Null if neither, as
    /// for a Job that only waits its turn.
    /// </summary>
    public static string? FailureOrWaitingReason(this Video video) => video.State == VideoState.Failed
        ? video.FailureReason
        : video.Jobs.FirstOrDefault(job => job.State == JobState.Waiting && job.LastError is not null)?.LastError;
}
