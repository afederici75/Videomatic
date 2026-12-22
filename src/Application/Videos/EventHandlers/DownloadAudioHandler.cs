namespace Videomatic.Application.Videos.EventHandlers;

/// <summary>
/// Brings the audio of a Video whose details are in its note to the audio folder. Runs in the network lane.
/// It tells its download Job how far it has got. A failed attempt is recorded on the Job, which waits for the
/// next or gives up.
/// </summary>
internal sealed partial class DownloadAudioHandler(
    IRepository<Video> videos, IAudioDownloader downloader, TimeProvider timeProvider,
    ILogger<DownloadAudioHandler> logger)
    : IDomainEventHandler<VideoDetailsFetchedEvent>
{
    private const string Downloading = "Downloading";
    private const string LastAttemptLost = "The app stopped during the last attempt.";

    private readonly IRepository<Video> _videos = videos ?? throw new ArgumentNullException(nameof(videos));
    private readonly IAudioDownloader _downloader = downloader ?? throw new ArgumentNullException(nameof(downloader));
    private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    private readonly ILogger<DownloadAudioHandler> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public async Task Handle(VideoDetailsFetchedEvent domainEvent, CancellationToken cancellationToken)
    {
        Activity.Current.TagVideo(domainEvent.VideoId, domainEvent.ProviderVideoId);
        var video = await _videos.GetByIdAsync(domainEvent.VideoId, cancellationToken);
        if (video is not { State: VideoState.DetailsFetched })
        {
            // Deleted, Deleting, failed, or its audio already downloaded by an earlier run.
            LogAudioNotNeeded(domainEvent.VideoId, video?.State);
            return;
        }

        if (!await TryStartAttemptAsync(video, cancellationToken))
        {
            return;
        }

        Activity.Current.TagJob(video.DownloadJob()!);

        var lastPercent = JobProgress.Nothing;
        var downloaded = await _downloader.DownloadAsync(
            video.ProviderVideoId,
            async percent =>
            {
                if (percent <= lastPercent)
                {
                    return;
                }

                lastPercent = percent;
                video.JobProgressReported(JobKind.Download, new JobProgress(percent, Downloading));
                await _videos.UpdateAsync(video, cancellationToken);
            },
            cancellationToken);
        if (!downloaded.IsSuccessful())
        {
            await RecordFailureAsync(video, downloaded.IsInvalid(), downloaded.RefusalMessage(), cancellationToken);
            return;
        }

        video.AudioDownloaded(_timeProvider);
        await _videos.UpdateAsync(video, cancellationToken);
    }

    // Claims the download Job and saves it, before any work starts, so that a Delete can find it running and
    // stop it. False if there is no attempt to make: the Job is held, not due, or has given up.
    private async Task<bool> TryStartAttemptAsync(Video video, CancellationToken cancellationToken)
    {
        var job = video.DownloadJob()!;
        var now = _timeProvider.GetUtcNow();
        if (job.IsHeld(now))
        {
            LogJobStillHeld(video.Id, job.LeaseUntil);
            return false;
        }

        if (job.IsNotDue(now))
        {
            LogJobNotDueYet(video.Id, job.EarliestStart);
            return false;
        }

        if (job.LostItsLastAttempt(now))
        {
            video.JobGaveUp(JobKind.Download, LastAttemptLost, _timeProvider);
            await _videos.UpdateAsync(video, cancellationToken);
            LogAttemptFailed(video.Id, givenUp: true, LastAttemptLost);
            return false;
        }

        video.JobClaimed(JobKind.Download, _timeProvider);
        await _videos.UpdateAsync(video, cancellationToken);
        return true;
    }

    // A refusal that will last, such as a removed video, gives up at once; anything else is tried again.
    private async Task RecordFailureAsync(
        Video video, bool lasting, string error, CancellationToken cancellationToken)
    {
        if (lasting)
        {
            video.JobGaveUp(JobKind.Download, error, _timeProvider);
        }
        else
        {
            video.JobAttemptFailed(JobKind.Download, error, _timeProvider);
        }

        await _videos.UpdateAsync(video, cancellationToken);
        LogAttemptFailed(video.Id, lasting, error);
    }

    [LoggerMessage(LogLevel.Information, "The download Job of Video {VideoId} is still held until {LeaseUntil}")]
    private partial void LogJobStillHeld(VideoId videoId, DateTimeOffset? leaseUntil);

    [LoggerMessage(LogLevel.Information, "The download Job of Video {VideoId} is not due until {EarliestStart}")]
    private partial void LogJobNotDueYet(VideoId videoId, DateTimeOffset earliestStart);

    [LoggerMessage(LogLevel.Information, "The audio of Video {VideoId} is not needed, as it is {State}")]
    private partial void LogAudioNotNeeded(VideoId videoId, VideoState? state);

    [LoggerMessage(LogLevel.Warning, "The audio of Video {VideoId} could not be downloaded (given up: {GivenUp}): {Error}")]
    private partial void LogAttemptFailed(VideoId videoId, bool givenUp, string error);
}
