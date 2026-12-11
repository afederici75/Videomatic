using Videomatic.Application.Videos.Specifications;

namespace Videomatic.Application.Videos.Queries;

/// <summary>Every Video, oldest first.</summary>
public sealed record ListVideosQuery : IQuery<Result<IReadOnlyList<ListVideosQuery.Item>>>
{
    /// <summary>One Video of a list.</summary>
    public sealed record Item(VideoId Id, string Provider, string ProviderVideoId, string Address, string State)
    {
        internal static Item From(Video video) => new(
            video.Id,
            video.ProviderVideoId.ProviderName,
            video.ProviderVideoId.Value,
            video.ProviderVideoId.ToAddress(),
            video.State.ToString());
    }

    internal sealed class Handler(IReadRepository<Video> videos)
        : IQueryHandler<ListVideosQuery, Result<IReadOnlyList<Item>>>
    {
        private readonly IReadRepository<Video> _videos = videos ?? throw new ArgumentNullException(nameof(videos));

        public async Task<Result<IReadOnlyList<Item>>> Handle(
            ListVideosQuery query, CancellationToken cancellationToken)
        {
            var found = await _videos.ListAsync(new VideosListSpecification(), cancellationToken);
            return Result.Success<IReadOnlyList<Item>>([.. found.Select(Item.From)]);
        }
    }
}
