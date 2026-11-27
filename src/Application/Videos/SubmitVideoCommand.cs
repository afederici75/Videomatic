using Ardalis.Result;
using Videomatic.Domain.Videos;
using Videomatic.SharedKernel.Messaging;

namespace Videomatic.Application.Videos;

/// <summary>
/// The person's submission of an address. Submitting a known Video, in any link style, returns it and
/// changes nothing, so that repeating a request is safe.
/// </summary>
public sealed record SubmitVideoCommand(string Address) : ICommand<Result<SubmittedVideo>>
{
    public const string NotYouTubeMessage = "Only YouTube addresses are accepted.";

    public sealed class Handler(IVideoRepository videos) : ICommandHandler<SubmitVideoCommand, Result<SubmittedVideo>>
    {
        private readonly IVideoRepository _videos = videos;

        public async ValueTask<Result<SubmittedVideo>> Handle(
            SubmitVideoCommand command, CancellationToken cancellationToken)
        {
            if (YouTubeAddress.Read(command.Address) is not { } providerVideoId)
            {
                return Result.Invalid(new ValidationError(NotYouTubeMessage));
            }

            if (await _videos.Find(providerVideoId, cancellationToken) is { } known)
            {
                return new SubmittedVideo(known, IsNew: false);
            }

            var video = Video.Create(providerVideoId, YouTubeAddress.For(providerVideoId));
            if (await _videos.TryAdd(video, cancellationToken))
            {
                return new SubmittedVideo(video, IsNew: true);
            }

            var winner = await _videos.Find(providerVideoId, cancellationToken)
                ?? throw new InvalidOperationException($"{providerVideoId} was neither added nor found.");
            return new SubmittedVideo(winner, IsNew: false);
        }
    }
}
