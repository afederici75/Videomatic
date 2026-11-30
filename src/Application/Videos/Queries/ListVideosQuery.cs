using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;
using Videomatic.Application.Videos.Specifications;

namespace Videomatic.Application.Videos.Queries;

/// <summary>
/// Videos, oldest first: all of them, or the one named by its YouTube ID or any address of it. A name
/// no Video has finds nothing. They are read as they are consumed, not gathered first.
/// </summary>
public sealed record ListVideosQuery(string? AddressOrId = null) : IQuery<IAsyncEnumerable<VideoListItem>>
{
    /// <summary>The video asked for, for logs. Null if all are, or none is named.</summary>
    [JsonIgnore]
    public ProviderVideoId? ProviderVideoId =>
        Domain.Videos.ValueObjects.ProviderVideoId.TryParse(AddressOrId, out var named) ? named : null;

    internal sealed class Validator : AbstractValidator<ListVideosQuery>
    {
        public Validator() => RuleFor(query => query.AddressOrId)
            .NamesAVideo()
            .When(query => query.AddressOrId is not null);
    }

    internal sealed class Handler(IReadRepository<Video> videos)
        : IQueryHandler<ListVideosQuery, IAsyncEnumerable<VideoListItem>>
    {
        private readonly IReadRepository<Video> _videos = videos ?? throw new ArgumentNullException(nameof(videos));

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
            await foreach (var video in _videos.AsAsyncEnumerable(specification).WithCancellation(cancellationToken))
            {
                yield return VideoListItem.From(video);
            }
        }
    }
}
