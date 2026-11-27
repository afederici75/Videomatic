using System.Runtime.CompilerServices;
using Videomatic.Application.Videos.Specifications;

namespace Videomatic.Application.Videos.Queries;

/// <summary>
/// Videos, oldest first: all of them, or the one named by its YouTube ID or any address of it. A name
/// no Video has finds nothing. They are read as they are consumed, not gathered first.
/// </summary>
public sealed record ListVideosQuery(string? AddressOrId = null) : IQuery<IAsyncEnumerable<ListVideosResponse>>
{
    internal sealed class Handler(IReadRepository<Video> videos)
        : IQueryHandler<ListVideosQuery, IAsyncEnumerable<ListVideosResponse>>
    {
        private readonly IReadRepository<Video> _videos = videos;

        public Task<IAsyncEnumerable<ListVideosResponse>> Handle(
            ListVideosQuery query, CancellationToken cancellationToken)
        {
            if (query.AddressOrId is null)
            {
                return Task.FromResult(Read(new VideosSpecification(), cancellationToken));
            }

            return Task.FromResult(YouTubeAddress.TryParseAddressOrId(query.AddressOrId, out var only)
                ? Read(new VideosSpecification(only), cancellationToken)
                : AsyncEnumerable.Empty<ListVideosResponse>());
        }

        private async IAsyncEnumerable<ListVideosResponse> Read(
            VideosSpecification specification, [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            await foreach (var video in _videos.AsAsyncEnumerable(specification).WithCancellation(cancellationToken))
            {
                yield return ListVideosResponse.From(video);
            }
        }
    }
}
