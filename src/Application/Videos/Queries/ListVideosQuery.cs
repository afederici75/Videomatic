using Videomatic.Application.Videos.Specifications;

namespace Videomatic.Application.Videos.Queries;

/// <summary>Every Video, oldest first.</summary>
public sealed record ListVideosQuery : IQuery<Result<IReadOnlyList<ListVideosQuery.Item>>>
{
    /// <summary>One Video of a list.</summary>
    /// <param name="Id">The Video's ID.</param>
    /// <param name="Provider">The site it comes from.</param>
    /// <param name="ProviderVideoId">The Provider's ID for it.</param>
    /// <param name="Address">Where it can be watched.</param>
    /// <param name="Title">What its note says; null while it has no readable note.</param>
    /// <param name="State">Where it stands.</param>
    /// <param name="Reason">Why it failed or waits.</param>
    public sealed record Item(
        VideoId Id, string Provider, string ProviderVideoId, string Address, string? Title, string State,
        string? Reason)
    {
        internal static Item From(Video video, string? title) => new(
            video.Id,
            video.ProviderVideoId.ProviderName,
            video.ProviderVideoId.Value,
            video.ProviderVideoId.ToAddress(),
            title,
            video.State.ToString(),
            video.FailureOrWaitingReason());
    }

    internal sealed class Handler(IReadRepository<Video> videos, IVault vault)
        : IQueryHandler<ListVideosQuery, Result<IReadOnlyList<Item>>>
    {
        private readonly IReadRepository<Video> _videos = videos ?? throw new ArgumentNullException(nameof(videos));

        private readonly IVault _vault = vault ?? throw new ArgumentNullException(nameof(vault));

        public async Task<Result<IReadOnlyList<Item>>> Handle(
            ListVideosQuery query, CancellationToken cancellationToken)
        {
            var found = await _videos.ListAsync(new VideosListSpecification(), cancellationToken);
            var details = await _vault.ReadDetailsAsync(found, cancellationToken);
            return Result.Success<IReadOnlyList<Item>>(
                [.. found.Select(video => Item.From(video, details.GetValueOrDefault(video.Id)?.Title))]);
        }
    }
}
