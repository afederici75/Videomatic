namespace Videomatic.Application.Videos;

/// <summary>What more than one part of the app asks of a Video, or of what names one.</summary>
internal static class VideoExtensions
{
    /// <summary>A rule that more than one validator applies.</summary>
    public static IRuleBuilderOptions<T, string?> NamesAVideo<T>(this IRuleBuilder<T, string?> rule) => rule
        .Must(text => ProviderVideoId.TryParse(text, out _))
        .WithMessage(VideoMessages.NotAVideo);

    /// <summary>
    /// Whether the Video's Import stopped at that Job and is not yet Failed. A Video submitted again since,
    /// Failed already, or being Deleted, is not.
    /// </summary>
    public static bool ImportStoppedAt(this Video video, JobId jobId) =>
        video.State is VideoState.Submitted or VideoState.DetailsFetched or VideoState.AudioDownloaded
        && video.Jobs.Any(job => job.Id == jobId && job.State == JobState.Failed);
}
