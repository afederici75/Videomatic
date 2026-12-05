using System.Text.Json.Serialization;
using Videomatic.Application.Videos.Specifications;

namespace Videomatic.Application.Videos.Commands;

/// <summary>
/// The person's submission of a video, by its YouTube ID or any address of it. A Video already in the
/// library is refused as a conflict, or with a <see cref="DuplicateException"/> if it was added meanwhile.
/// The Provider is asked about the video first, so that one it has no details for is refused, with the
/// Provider's reason, and nothing is saved.
/// </summary>
public sealed record SubmitVideoCommand(string Address) : ICommand<Result<SubmitVideoResponse>>
{
    /// <summary>The video the address names, for logs and spans. Null if it names none.</summary>
    [JsonIgnore]
    public ProviderVideoId? ProviderVideoId =>
        Domain.Videos.ValueObjects.ProviderVideoId.TryParse(Address, out var named) ? named : null;

    internal sealed class Validator : AbstractValidator<SubmitVideoCommand>
    {
        public Validator() => RuleFor(command => command.Address).NamesAVideo();
    }

    internal sealed class Handler(
        IRepository<Video> videos, IReadRepository<Video> known, IVideoDetailsFetcher fetcher, TimeProvider timeProvider)
        : ICommandHandler<SubmitVideoCommand, Result<SubmitVideoResponse>>
    {
        private readonly IRepository<Video> _videos = videos ?? throw new ArgumentNullException(nameof(videos));
        private readonly IReadRepository<Video> _known = known ?? throw new ArgumentNullException(nameof(known));
        private readonly IVideoDetailsFetcher _fetcher = fetcher ?? throw new ArgumentNullException(nameof(fetcher));
        private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

        public async Task<Result<SubmitVideoResponse>> Handle(
            SubmitVideoCommand command, CancellationToken cancellationToken)
        {
            var providerVideoId = ProviderVideoId.Parse(command.Address);
            // Before asking the Provider, which takes seconds and may say something else about it.
            if (await _known.AnyAsync(new VideosSpecification(providerVideoId), cancellationToken))
            {
                return Result.Conflict(VideoMessages.AlreadyInLibrary);
            }

            var details = await _fetcher.FetchAsync(providerVideoId, cancellationToken);
            if (!details.IsSuccessful())
            {
                return details.Status == ResultStatus.Invalid
                    ? Result.Invalid(details.ValidationErrors)
                    : Result.Invalid(new ValidationError($"{VideoMessages.NotAdded} {details.RefusalMessage()}"));
            }

            var video = Video.Create(providerVideoId, _timeProvider);
            // Saves at once, which is when the database gives the Video its ID.
            await _videos.AddAsync(video, cancellationToken);
            return Result.Created(SubmitVideoResponse.From(video));
        }
    }
}
