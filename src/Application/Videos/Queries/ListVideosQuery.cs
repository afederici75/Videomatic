using System.Runtime.CompilerServices;
using Videomatic.Application.Videos.Specifications;

namespace Videomatic.Application.Videos.Queries;

/// <summary>
/// Videos, oldest first: all of them, or the one named by its YouTube ID or any address of it. A name
/// no Video has finds nothing. They are read as they are consumed, not gathered first.
/// </summary>
public sealed record ListVideosQuery(string? AddressOrId = null) : IQuery<IAsyncEnumerable<ListVideosQuery.Item>>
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

    internal sealed class Validator : AbstractValidator<ListVideosQuery>
    {
        public Validator() => RuleFor(query => query.AddressOrId)
            .NamesAVideo()
            .When(query => query.AddressOrId is not null);
    }

    internal sealed class Handler(IReadRepository<Video> videos)
        : IQueryHandler<ListVideosQuery, IAsyncEnumerable<Item>>
    {
        private readonly IReadRepository<Video> _videos = videos ?? throw new ArgumentNullException(nameof(videos));

        public Task<IAsyncEnumerable<Item>> Handle(
            ListVideosQuery query, CancellationToken cancellationToken)
        {
            ISpecification<Video> specification = query.AddressOrId is null
                ? new VideosListSpecification()
                : new VideoByProviderVideoIdSpecification(ProviderVideoId.Parse(query.AddressOrId));
            return Task.FromResult(Read(specification, cancellationToken));
        }

        private async IAsyncEnumerable<Item> Read(
            ISpecification<Video> specification, [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await foreach (var video in _videos.AsAsyncEnumerable(specification).WithCancellation(cancellationToken))
            {
                yield return Item.From(video);
            }
        }
    }
}
