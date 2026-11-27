namespace Videomatic.Application.Videos.Commands;

/// <summary>
/// The first Job of an Import: asks the Provider for the video's details and puts them in a Video note.
/// Running it again uses the note already there.
/// </summary>
public sealed record FetchDetailsCommand(VideoId VideoId) : IJobCommand
{
    internal sealed class Handler(IRepository<Video> videos, IVideoDetailsFetcher fetcher, IVault vault)
        : ICommandHandler<FetchDetailsCommand, Result>
    {
        private readonly IRepository<Video> _videos = videos ?? throw new ArgumentNullException(nameof(videos));
        private readonly IVideoDetailsFetcher _fetcher = fetcher ?? throw new ArgumentNullException(nameof(fetcher));
        private readonly IVault _vault = vault ?? throw new ArgumentNullException(nameof(vault));

        public async Task<Result> Handle(FetchDetailsCommand command, CancellationToken cancellationToken)
        {
            var video = await _videos.GetByIdAsync(command.VideoId, cancellationToken);
            if (video is not { State: VideoState.Importing })
            {
                return Result.Success();
            }

            // Looked for first, so that a Vault that cannot be searched costs YouTube nothing.
            var before = await _vault.FindNote(video.ProviderVideoId, video.NoteLocation, cancellationToken);
            if (!before.IsSuccessful() && before.Status != ResultStatus.NotFound)
            {
                return before.ToRefusal();
            }

            var details = await _fetcher.Fetch(video.ProviderVideoId, video.Address, cancellationToken);
            if (!details.IsSuccessful())
            {
                return details.ToRefusal();
            }

            // Looked for again, as one may have arrived meanwhile, such as by syncing.
            var note = await _vault.FindNote(video.ProviderVideoId, video.NoteLocation, cancellationToken);
            if (note.Status == ResultStatus.NotFound)
            {
                note = await CreateNote(video, details.Value, cancellationToken);
            }

            if (!note.IsSuccessful())
            {
                return note.ToRefusal();
            }

            video.FetchDetails(note.Value);
            return Result.Success();
        }

        private async Task<Result<NoteLocation>> CreateNote(
            Video video, VideoDetails details, CancellationToken cancellationToken)
        {
            video.StartNote();
            // Recorded first, so that a note this Import made is never taken for one it found.
            await _videos.UpdateAsync(video, cancellationToken);
            var created = await _vault.CreateNote(video.ProviderVideoId, video.Address, details, cancellationToken);
            if (!created.IsSuccessful())
            {
                video.AbandonNote();
                await _videos.UpdateAsync(video, cancellationToken);
            }

            return created;
        }
    }
}
