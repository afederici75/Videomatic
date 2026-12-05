namespace Videomatic.Application.Videos.EventHandlers;

/// <summary>
/// Stops the Import of a Video whose Job gave up: removes the note it made, then marks the Video Failed.
/// A Vault that cannot be reached leaves the Video as it is, and the event is published again.
/// </summary>
internal sealed class FailVideoHandler(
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
        var video = await _videos.GetByIdAsync(domainEvent.VideoId, cancellationToken)
            ?? throw new AppException($"Video {domainEvent.VideoId} was not found.");
        if (!video.ImportStoppedAt(domainEvent.JobId))
        {
            _logger.LogFailingNotWanted(video.Id, video.State);
            return;
        }

        // A Video without a location has made no note, so one there is older and stays.
        if (video.NoteLocation is { } note)
        {
            var removed = await _vault.RemoveNoteAsync(note, cancellationToken);
            if (!removed.IsSuccessful())
            {
                throw new AppException($"The note of Video {video.Id} could not be removed: {removed.RefusalMessage()}");
            }
        }

        video.Failed();
        await _videos.UpdateAsync(video, cancellationToken);
    }
}

internal static partial class FailVideoHandlerLogging
{
    [LoggerMessage(LogLevel.Information, "Video {VideoId} was not failed, as it is {State} and its Import did not stop there")]
    public static partial void LogFailingNotWanted(this ILogger logger, VideoId videoId, VideoState state);
}
