using Videomatic.Application.Jobs;
using Videomatic.Application.Videos.Specifications;

namespace Videomatic.Application.Videos.Commands;

/// <summary>
/// The person's submission of a video, by its YouTube ID or any address of it. A new or Failed Video
/// starts its Import; any other is refused as a duplicate and left as it is.
/// </summary>
public sealed record SubmitVideoCommand(string Address) : ICommand<Result<SubmitVideoResponse>>
{
    internal sealed class Validator : AbstractValidator<SubmitVideoCommand>
    {
        public Validator() => RuleFor(command => command.Address).NamesAVideo();
    }

    internal sealed class Handler(IRepository<Video> videos, IRepository<Job> jobs, TimeProvider timeProvider)
        : ICommandHandler<SubmitVideoCommand, Result<SubmitVideoResponse>>
    {
        private readonly IRepository<Video> _videos = videos ?? throw new ArgumentNullException(nameof(videos));
        private readonly IRepository<Job> _jobs = jobs ?? throw new ArgumentNullException(nameof(jobs));
        private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

        public async Task<Result<SubmitVideoResponse>> Handle(
            SubmitVideoCommand command, CancellationToken cancellationToken)
        {
            var providerVideoId = ProviderVideoId.Parse(command.Address);
            var video = await _videos.FirstOrDefaultAsync(
                new VideoByProviderIdSpecification(providerVideoId), cancellationToken);
            if (video is null)
            {
                video = Video.Create(providerVideoId, providerVideoId.ToAddress());
                // Saves at once, which is when the database gives the Video its ID.
                await _videos.AddAsync(video, cancellationToken);
            }
            else if (video.State == VideoState.Failed)
            {
                video.Submit();
                await _videos.UpdateAsync(video, cancellationToken);
                await _jobs.RestartGivenUp(
                    [video.Id], _timeProvider.GetUtcNow().UtcDateTime, cancellationToken);
            }
            else
            {
                return Result.Conflict(VideoMessages.AlreadyThere);
            }

            return Result.Created(SubmitVideoResponse.From(video));
        }
    }
}
