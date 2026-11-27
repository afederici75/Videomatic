using System.Net;

namespace Videomatic.Cli.Videos;

/// <summary>Asks the app how one Video is getting on.</summary>
internal sealed class GetVideoOverHttpHandler(AppClient app)
    : IQueryHandler<GetVideoQuery, Result<GetVideoResponse>>
{
    private readonly AppClient _app = app ?? throw new ArgumentNullException(nameof(app));

    public async Task<Result<GetVideoResponse>> Handle(GetVideoQuery query, CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, VideoRoutes.One(query.VideoId));
        using var response = await _app.Send(
            request, HttpCompletionOption.ResponseContentRead, cancellationToken, mayBeMissing: true);
        return response.StatusCode switch
        {
            HttpStatusCode.NotFound => Result.NotFound(),
            HttpStatusCode.OK => await _app.Read<GetVideoResponse>(response, cancellationToken),
            _ => throw _app.Unexpected(response),
        };
    }
}
