using Videomatic.Domain.Videos;
using Videomatic.SharedKernel.Messaging;

namespace Videomatic.Application.Videos;

public sealed record ListVideosQuery : IQuery<IReadOnlyList<Video>>
{
    public sealed class Handler(IVideoRepository videos) : IQueryHandler<ListVideosQuery, IReadOnlyList<Video>>
    {
        private readonly IVideoRepository _videos = videos;

        public async ValueTask<IReadOnlyList<Video>> Handle(ListVideosQuery query, CancellationToken cancellationToken) =>
            await _videos.List(cancellationToken);
    }
}
