using Videomatic.Application.Videos.Specifications;

namespace Videomatic.Application.Videos.Commands;

/// <summary>
/// The person's submission of an address. Submitting a known Video, in any link style, returns it and
/// changes nothing, so that repeating a request is safe. A new Video's result says it was created.
/// </summary>
public sealed record SubmitVideoCommand(string Address) : ICommand<Result<SubmitVideoResponse>>
{
    public const string NotYouTubeMessage = "Only YouTube addresses are accepted.";

    internal sealed class Validator : AbstractValidator<SubmitVideoCommand>
    {
        public Validator() => RuleFor(command => command.Address)
            .Must(address => YouTubeAddress.TryParse(address, out _))
            .WithMessage(NotYouTubeMessage);
    }

    internal sealed class Handler(IRepository<Video> videos)
        : ICommandHandler<SubmitVideoCommand, Result<SubmitVideoResponse>>
    {
        private readonly IRepository<Video> _videos = videos;

        public async Task<Result<SubmitVideoResponse>> Handle(
            SubmitVideoCommand command, CancellationToken cancellationToken)
        {
            if (!YouTubeAddress.TryParse(command.Address, out var providerVideoId))
            {
                throw new InvalidOperationException("The validator lets only YouTube addresses through.");
            }

            var same = new VideoByProviderVideoIdSpecification(providerVideoId);
            var known = await _videos.FindAsync(same, cancellationToken);
            if (known.IsSuccess)
            {
                return Result.Success(SubmitVideoResponse.From(known.Value));
            }

            var video = Video.Create(providerVideoId, YouTubeAddress.For(providerVideoId));
            try
            {
                await _videos.AddAsync(video, cancellationToken);
                return Result.Created(SubmitVideoResponse.From(video));
            }
            catch (DuplicateException)
            {
                // The same Video was submitted at the same moment, and the other submission saved it.
                var winner = await _videos.FindAsync(same, cancellationToken);
                return winner.IsSuccess
                    ? Result.Success(SubmitVideoResponse.From(winner.Value))
                    : throw new InvalidOperationException($"{providerVideoId} was neither added nor found.");
            }
        }
    }
}
