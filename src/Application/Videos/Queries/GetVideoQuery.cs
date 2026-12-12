namespace Videomatic.Application.Videos.Queries;

/// <summary>One Video, by its ID. An ID no Video has is not found.</summary>
public sealed record GetVideoQuery(VideoId Id) : IQuery<Result<GetVideoQuery.Response>>
{
    /// <summary>The Video that was asked for.</summary>
    public sealed record Response(VideoId Id, string Provider, string ProviderVideoId, string Address, string State)
    {
        internal static Response From(Video video) => new(
            video.Id,
            video.ProviderVideoId.ProviderName,
            video.ProviderVideoId.Value,
            video.ProviderVideoId.ToAddress(),
            video.State.ToString());
    }

    internal sealed class Handler(IReadRepository<Video> videos)
        : IQueryHandler<GetVideoQuery, Result<Response>>
    {
        private readonly IReadRepository<Video> _videos = videos ?? throw new ArgumentNullException(nameof(videos));

        public async Task<Result<Response>> Handle(GetVideoQuery query, CancellationToken cancellationToken)
        {
            var video = await _videos.GetByIdAsync(query.Id, cancellationToken);
            return video is null ? Result.NotFound(VideoMessages.NotFound) : Result.Success(Response.From(video));
        }
    }
}
