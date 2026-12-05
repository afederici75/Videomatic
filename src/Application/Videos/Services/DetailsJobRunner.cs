namespace Videomatic.Application.Videos.Services;

/// <summary>
/// The work of a Video's details Job: asks the Provider about the video and puts what it says in a new
/// Video note. A Video no longer Submitted is left as it is. A video the Provider will never give, or
/// cannot be imported as it stands, is forbidden, so that the Job gives up at once. One cut short by Ctrl+C
/// is unavailable, so that the attempt is handed back.
/// </summary>
public sealed class DetailsJobRunner(
    IRepository<Video> videos, IVideoProvider provider, IVault vault, TimeProvider timeProvider,
    ILogger<DetailsJobRunner> logger)
    : IJobRunner
{
    private readonly IRepository<Video> _videos = videos ?? throw new ArgumentNullException(nameof(videos));
    private readonly IVideoProvider _provider = provider ?? throw new ArgumentNullException(nameof(provider));
    private readonly IVault _vault = vault ?? throw new ArgumentNullException(nameof(vault));
    private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    private readonly ILogger<DetailsJobRunner> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public static JobKind Kind => JobKind.Details;

    // Picked: downloads 5 to 10 s apart were tested and not refused, and nothing shorter was tried.
    public static TimeSpan TimeBetweenStarts => TimeSpan.FromSeconds(5);

    public async Task<Result> RunAsync(VideoId videoId, CancellationToken cancellationToken)
    {
        var video = await _videos.GetByIdAsync(videoId, cancellationToken);
        if (video is null)
        {
            return Result.NotFound(VideoMessages.NotFound);
        }

        if (video.State != VideoState.Submitted)
        {
            _logger.LogDetailsNotWanted(video.Id, video.State);
            return Result.Success();
        }

        var details = await _provider.FetchDetailsAsync(video.ProviderVideoId, cancellationToken);
        if (!details.IsSuccessful())
        {
            return details.Status switch
            {
                ResultStatus.Forbidden or ResultStatus.Invalid => Result.Forbidden(details.RefusalMessage()),
                ResultStatus.Unavailable => Result.Unavailable(details.RefusalMessage()),
                _ => Result.Error(details.RefusalMessage()),
            };
        }

        var note = await _vault.CreateNoteAsync(video.ProviderVideoId, details.Value, cancellationToken);
        if (!note.IsSuccessful())
        {
            return Result.Error(note.RefusalMessage());
        }

        video.DetailsFetched(note.Value, _timeProvider);
        await _videos.UpdateAsync(video, cancellationToken);
        return Result.Success();
    }
}

internal static partial class DetailsJobRunnerLogging
{
    [LoggerMessage(LogLevel.Information, "The details of Video {VideoId} were not fetched, as it is {State}")]
    public static partial void LogDetailsNotWanted(this ILogger logger, VideoId videoId, VideoState state);
}
