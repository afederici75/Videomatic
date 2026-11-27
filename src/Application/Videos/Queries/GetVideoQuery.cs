using Videomatic.Application.Jobs.Specifications;

namespace Videomatic.Application.Videos.Queries;

/// <summary>One Video, as asked about again and again while its Import is watched.</summary>
public sealed record GetVideoQuery(VideoId VideoId) : IQuery<Result<GetVideoResponse>>
{
    internal sealed class Handler(IReadRepository<Video> videos, IReadRepository<Job> jobs, IVault vault)
        : IQueryHandler<GetVideoQuery, Result<GetVideoResponse>>
    {
        private readonly IReadRepository<Video> _videos = videos ?? throw new ArgumentNullException(nameof(videos));
        private readonly IReadRepository<Job> _jobs = jobs ?? throw new ArgumentNullException(nameof(jobs));
        private readonly IVault _vault = vault ?? throw new ArgumentNullException(nameof(vault));

        public async Task<Result<GetVideoResponse>> Handle(GetVideoQuery query, CancellationToken cancellationToken)
        {
            // The Jobs first: one seen to have succeeded then has its result on the Video read next.
            var videoJobs = await _jobs.ListAsync(new JobsSpecification(query.VideoId), cancellationToken);
            var video = await _videos.GetByIdAsync(query.VideoId, cancellationToken);
            if (video is null)
            {
                return Result.NotFound();
            }

            var title = await _vault.TitleOf(video, cancellationToken);
            return new GetVideoResponse(
                video.Id,
                video.ProviderVideoId.ProviderName,
                video.ProviderVideoId.Value,
                video.Address,
                title,
                video.State.ToString(),
                VideoReason.Of(video, videoJobs, _vault.Check),
                [.. videoJobs.Select(VideoJobItem.From)]);
        }
    }
}
