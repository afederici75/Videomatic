namespace Videomatic.Application.Videos.Commands;

/// <summary>
/// The work of a Video's details Job: puts its details in a new Video note. So far the note holds only
/// the Provider's ID. A Video no longer Submitted is left as it is.
/// </summary>
public sealed record FetchDetailsCommand(VideoId VideoId) : ICommand<Result>
{
    internal sealed class Handler(
        IRepository<Video> videos, IVault vault, TimeProvider timeProvider, ILogger<Handler> logger)
        : ICommandHandler<FetchDetailsCommand, Result>
    {
        private readonly IRepository<Video> _videos = videos ?? throw new ArgumentNullException(nameof(videos));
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

            if (video.State != VideoState.Submitted)
            {
                _logger.LogDetailsNotWanted(video.Id, video.State);
                return Result.Success();
            }

            var note = await _vault.CreateNoteAsync(video.ProviderVideoId, cancellationToken);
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
