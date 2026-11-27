namespace Videomatic.Application.Videos;

/// <summary>Why a Video failed, or why its Import is not moving.</summary>
internal static class VideoReason
{
    /// <param name="checkVault">Asked only when an Import is not moving.</param>
    public static string? Of(Video video, IReadOnlyCollection<Job> jobs, Func<Result> checkVault)
    {
        if (video.State == VideoState.Failed)
        {
            return video.FailureReason;
        }

        var unfinished = jobs.FirstOrDefault(job => job.State != JobState.Succeeded);
        var nothingWaits = (unfinished is null && jobs.Count > 0) || unfinished?.State == JobState.Running;
        if (nothingWaits)
        {
            return null;
        }

        var vault = checkVault();
        if (!vault.IsSuccessful())
        {
            return vault.RefusalMessage();
        }

        return unfinished?.State == JobState.Waiting
            ? unfinished.LastError ?? VideoMessages.WaitingForItsTurn
            : unfinished?.LastError;
    }
}
