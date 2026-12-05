using Videomatic.Application.Videos.Specifications;

namespace Videomatic.Application.Videos.Commands;

/// <summary>
/// The person's submission of a video, by its YouTube ID or any address of it. A new Video is added; a
/// Failed or Deleted one starts its Import over on the same record. Any other known Video is refused as a
/// conflict, or with a <see cref="DuplicateException"/> if it was added meanwhile. The Provider is asked
/// about the video first, so that one it has no details for is refused, with the Provider's reason, and
/// nothing is saved.
/// </summary>
public sealed record SubmitVideoCommand(string Address) : ICommand<Result<SubmitVideoResponse>>
{
    internal sealed class Validator : AbstractValidator<SubmitVideoCommand>
    {
        public Validator() => RuleFor(command => command.Address).NamesAVideo();
    }

    internal sealed class Handler(IRepository<Video> videos, IVideoDetailsFetcher fetcher, TimeProvider timeProvider)
        : ICommandHandler<SubmitVideoCommand, Result<SubmitVideoResponse>>
    {
        private readonly IRepository<Video> _videos = videos ?? throw new ArgumentNullException(nameof(videos));
        private readonly IVideoDetailsFetcher _fetcher = fetcher ?? throw new ArgumentNullException(nameof(fetcher));
        private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

        public async Task<Result<SubmitVideoResponse>> Handle(
            SubmitVideoCommand command, CancellationToken cancellationToken)
        {
            var providerVideoId = ProviderVideoId.Parse(command.Address);
            Activity.Current.TagVideo(providerVideoId);
            // Before asking the Provider, which takes seconds and may say something else about it.
            var known = await _videos.FirstOrDefaultAsync(
                new VideoByProviderVideoIdSpecification(providerVideoId), cancellationToken);
            if (known is not null)
            {
                Activity.Current.TagVideo(known);
                if (!CanStartOver(known))
                {
                    return Result.Conflict(VideoMessages.AlreadyInLibrary);
                }
            }

            var details = await _fetcher.FetchAsync(providerVideoId, cancellationToken);
            if (!details.IsSuccessful())
            {
                return details.Status == ResultStatus.Invalid
                    ? Result.Invalid(details.ValidationErrors)
                    : Result.Invalid(new ValidationError($"{VideoMessages.NotAdded} {details.RefusalMessage()}"));
            }

            if (known is not null)
            {
                known.Submitted(_timeProvider);
                await _videos.UpdateAsync(known, cancellationToken);
                return Result.Success(SubmitVideoResponse.From(known));
            }

            var video = Video.Create(providerVideoId, _timeProvider);
            // Saves at once, which is when the database gives the Video its ID.
            await _videos.AddAsync(video, cancellationToken);
            Activity.Current.TagVideo(video);
            return Result.Created(SubmitVideoResponse.From(video));
        }

        // A Video whose Import is under way, or that is Ready or Deleting, is refused.
        private static bool CanStartOver(Video video) => video.State is VideoState.Failed or VideoState.Deleted;
    }
}
