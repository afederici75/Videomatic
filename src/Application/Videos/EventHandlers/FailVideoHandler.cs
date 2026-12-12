namespace Videomatic.Application.Videos.EventHandlers;

/// <summary>
/// Stops the Import of a Video whose Job gave up: removes the note the Import made, then fails the Video.
/// A note that cannot be removed leaves the Video as it is, and the event is published again.
/// </summary>
internal sealed partial class FailVideoHandler(
    IRepository<Video> videos, IVault vault, ILogger<FailVideoHandler> logger)
    : IDomainEventHandler<JobGaveUpEvent>
{
    private readonly IRepository<Video> _videos = videos ?? throw new ArgumentNullException(nameof(videos));
    private readonly IVault _vault = vault ?? throw new ArgumentNullException(nameof(vault));
    private readonly ILogger<FailVideoHandler> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public async Task Handle(JobGaveUpEvent domainEvent, CancellationToken cancellationToken)
    {
        Activity.Current.TagVideo(domainEvent.VideoId, domainEvent.ProviderVideoId);
        Activity.Current.TagJob(domainEvent.JobId);
        var video = await _videos.GetByIdAsync(domainEvent.VideoId, cancellationToken);
        if (video is null)
        {
            LogVideoGone(domainEvent.VideoId);
            return;
        }

        if (!ImportStoppedAt(video, domainEvent.JobId))
        {
            LogFailingNotWanted(video.Id, video.State);
            return;
        }

        // A Video without a location has made no note, so one there is older and stays.
        if (video.NoteLocation is { } note)
        {
            var removed = await _vault.RemoveNoteAsync(note, cancellationToken);
            if (!removed.IsSuccessful())
            {
                throw new IOException($"The note of Video {video.Id} could not be removed: {removed.RefusalMessage()}");
            }
        }

        video.Failed();
        await _videos.UpdateAsync(video, cancellationToken);
    }

    // Not so for a Video submitted again since, Failed already, or being Deleted.
    private static bool ImportStoppedAt(Video video, JobId jobId) =>
        video.State is VideoState.Submitted or VideoState.DetailsFetched or VideoState.AudioDownloaded
        && video.Jobs.Any(job => job.Id == jobId && job.State == JobState.Failed);

    [LoggerMessage(LogLevel.Information, "Video {VideoId} was not found, so there is nothing to fail")]
    private partial void LogVideoGone(VideoId videoId);

    [LoggerMessage(LogLevel.Information, "Video {VideoId} was not failed, as it is {State} and its Import did not stop there")]
    private partial void LogFailingNotWanted(VideoId videoId, VideoState state);
}
