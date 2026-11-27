using System.Runtime.CompilerServices;
using Videomatic.Application.Jobs.Specifications;
using Videomatic.Application.Videos.Specifications;

namespace Videomatic.Application.Videos.Queries;

/// <summary>
/// Videos, oldest first: all of them, or the one named by its YouTube ID or any address of it. A name
/// no Video has finds nothing. They are read as they are consumed, not gathered first.
/// </summary>
public sealed record ListVideosQuery(string? AddressOrId = null) : IQuery<IAsyncEnumerable<VideoListItem>>
{
    internal sealed class Validator : AbstractValidator<ListVideosQuery>
    {
        public Validator() => RuleFor(query => query.AddressOrId)
            .NamesAVideo()
            .When(query => query.AddressOrId is not null);
    }

    internal sealed class Handler(IReadRepository<Video> videos, IReadRepository<Job> jobs, IVault vault)
        : IQueryHandler<ListVideosQuery, IAsyncEnumerable<VideoListItem>>
    {
        private readonly IReadRepository<Video> _videos = videos ?? throw new ArgumentNullException(nameof(videos));
        private readonly IReadRepository<Job> _jobs = jobs ?? throw new ArgumentNullException(nameof(jobs));
        private readonly IVault _vault = vault ?? throw new ArgumentNullException(nameof(vault));

        public Task<IAsyncEnumerable<VideoListItem>> Handle(
            ListVideosQuery query, CancellationToken cancellationToken)
        {
            var specification = query.AddressOrId is null
                ? new VideosSpecification()
                : new VideosSpecification(ProviderVideoId.Parse(query.AddressOrId));
            return Task.FromResult(Read(specification, cancellationToken));
        }

        private async IAsyncEnumerable<VideoListItem> Read(
            VideosSpecification specification, [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            // Read beforehand, because the database connection is busy while the Videos arrive.
            var all = await _jobs.ListAsync(new JobsSpecification(), cancellationToken);
            var jobsByVideo = all.ToLookup(job => job.VideoId);
            // Asked once for the whole list, and only if some Import is not moving.
            var vault = new Lazy<Result>(_vault.Check);
            await foreach (var video in _videos.AsAsyncEnumerable(specification).WithCancellation(cancellationToken))
            {
                yield return VideoListItem.From(
                    video,
                    await _vault.TitleOf(video, cancellationToken),
                    VideoReason.Of(video, [.. jobsByVideo[video.Id]], () => vault.Value));
            }
        }
    }
}
