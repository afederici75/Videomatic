using Videomatic.Application.Videos.Specifications;

namespace Videomatic.Application.Videos.Queries;

/// <summary>Every Video, oldest first.</summary>
public sealed record ListVideosQuery : IQuery<Result<ListVideosQuery.Response>>
{
    /// <summary>The list that was asked for.</summary>
    /// <param name="Items">The Videos, one row each.</param>
    public sealed record Response(IReadOnlyList<Item> Items);

    /// <summary>One Video of a list.</summary>
    /// <param name="Id">The Video's ID.</param>
    /// <param name="Provider">The site it comes from.</param>
    /// <param name="ProviderVideoId">The Provider's ID for it.</param>
    /// <param name="Address">Where it can be watched.</param>
    /// <param name="Title">The title fetched for it; null until its details are fetched.</param>
    /// <param name="State">Where it stands.</param>
    /// <param name="Reason">Why it failed or waits.</param>
    public sealed record Item(
        int Id, string Provider, string ProviderVideoId, string Address, string? Title, string State,
        string? Reason)
    {
        internal static Item From(Video video) => new(
            video.Id.Value,
            video.ProviderVideoId.ProviderName,
            video.ProviderVideoId.Value,
            video.ProviderVideoId.ToAddress(),
            video.Details?.Title,
            video.State.ToString(),
            video.FailureOrWaitingReason());
    }

    internal sealed class Handler(IReadRepository<Video> videos)
        : IQueryHandler<ListVideosQuery, Result<Response>>
    {
        private readonly IReadRepository<Video> _videos = videos ?? throw new ArgumentNullException(nameof(videos));

        public async Task<Result<Response>> Handle(
            ListVideosQuery query, CancellationToken cancellationToken)
        {
            var found = await _videos.ListAsync(new VideosListSpecification(), cancellationToken);
            return Result.Success(new Response([.. found.Select(Item.From)]));
        }
    }
}
