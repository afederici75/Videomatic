namespace Videomatic.Application.Videos.Commands;

/// <summary>
/// The work of a Video's details Job: asks the Provider about the video and puts what it says in a new
/// Video note. A Video no longer Submitted is left as it is. A video the Provider will never give, or
/// cannot be imported as it stands, is forbidden, so that the Job gives up at once. One cut short by Ctrl+C
/// is unavailable, so that the attempt is handed back.
/// </summary>
public sealed record FetchDetailsCommand(VideoId VideoId) : ICommand<Result>
{
    internal sealed class Handler(
        IRepository<Video> videos, IVideoDetailsFetcher fetcher, IVault vault, TimeProvider timeProvider,
        ILogger<Handler> logger)
        : ICommandHandler<FetchDetailsCommand, Result>
    {
        private readonly IRepository<Video> _videos = videos ?? throw new ArgumentNullException(nameof(videos));
        private readonly IVideoDetailsFetcher _fetcher = fetcher ?? throw new ArgumentNullException(nameof(fetcher));
        private readonly IVault _vault = vault ?? throw new ArgumentNullException(nameof(vault));
        private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
        private readonly ILogger<Handler> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        public async Task<Result> Handle(FetchDetailsCommand command, CancellationToken cancellationToken)
        {
            var video = await _videos.GetByIdAsync(command.VideoId, cancellationToken);
            if (video is null)
            {
                return Result.NotFound(VideoMessages.NotFound);
            }

            Activity.Current.TagVideo(video);

            if (video.State != VideoState.Submitted)
            {
                _logger.LogDetailsNotWanted(video.Id, video.State);
                return Result.Success();
            }

            var details = await _fetcher.FetchAsync(video.ProviderVideoId, cancellationToken);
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
}
