using Videomatic.Application.Videos.Specifications;

namespace Videomatic.Application.Videos.Commands;

/// <summary>
/// The person's submission of a video, by its YouTube ID or any address of it. A new Video is added; a Failed
/// one starts its Import over on the same record. Any other known Video is refused as a conflict, or with a
/// <see cref="DuplicateException"/> if it was added meanwhile. The Provider is asked about the video first,
/// so that one it has no details for is refused, with the Provider's reason, and nothing is saved.
/// </summary>
public sealed record SubmitVideoCommand(string Address) : ICommand<Result<SubmitVideoCommand.Response>>
{
    /// <summary>The Video a submission added, or started over.</summary>
    public sealed record Response(
        int Id, string Provider, string ProviderVideoId, string Address, string State)
    {
        internal static Response From(Video video) => new(
            video.Id.Value,
            video.ProviderVideoId.ProviderName,
            video.ProviderVideoId.Value,
            video.ProviderVideoId.ToAddress(),
            video.State.ToString());
    }

    internal sealed class Validator : AbstractValidator<SubmitVideoCommand>
    {
        public Validator() => RuleFor(command => command.Address).NamesAVideo();
    }

    internal sealed class Handler(IRepository<Video> videos, IVideoProvider provider, TimeProvider timeProvider)
        : ICommandHandler<SubmitVideoCommand, Result<Response>>
    {
        private readonly IRepository<Video> _videos = videos ?? throw new ArgumentNullException(nameof(videos));
        private readonly IVideoProvider _provider = provider ?? throw new ArgumentNullException(nameof(provider));
        private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

        public async Task<Result<Response>> Handle(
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
                if (known.State != VideoState.Failed)
                {
                    return Result.Conflict(VideoMessages.AlreadyInLibrary);
                }
            }

            var details = await _provider.FetchDetailsAsync(providerVideoId, cancellationToken);
            if (!details.IsSuccessful())
            {
                return details.Status == ResultStatus.Invalid
                    ? Result.Invalid(details.ValidationErrors)
                    : Result.Invalid(new ValidationError($"{VideoMessages.NotAdded} {details.RefusalMessage()}"));
            }

            if (known is not null)
            {
                known.ImportRestarted(_timeProvider);
                await _videos.UpdateAsync(known, cancellationToken);
                return Result.Success(Response.From(known));
            }

            var video = Video.Create(providerVideoId, _timeProvider);
            // Saves at once, which is when the database gives the Video its ID.
            await _videos.AddAsync(video, cancellationToken);
            Activity.Current.TagVideo(video);
            return Result.Created(Response.From(video));
        }
    }
}
