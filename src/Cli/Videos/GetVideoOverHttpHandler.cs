using System.Net;

namespace Videomatic.Cli.Videos;

/// <summary>Asks the app for one Video and turns its answer back into the query's result.</summary>
internal sealed class GetVideoOverHttpHandler(AppClient app)
    : IQueryHandler<GetVideoQuery, Result<GetVideoQuery.Response>>
{
    private readonly AppClient _app = app ?? throw new ArgumentNullException(nameof(app));

    public async Task<Result<GetVideoQuery.Response>> Handle(GetVideoQuery query, CancellationToken cancellationToken)
    {
        using var response = await _app.Send(
            new HttpRequestMessage(HttpMethod.Get, VideoRoutes.Named(query.Id)), cancellationToken);
        return response.StatusCode switch
        {
            HttpStatusCode.BadRequest => Result.Invalid(
                new ValidationError(await _app.ReadRefusal(response, cancellationToken))),
            HttpStatusCode.NotFound => Result.NotFound(await _app.ReadRefusal(response, cancellationToken)),
            HttpStatusCode.Conflict => Result.Conflict(await _app.ReadRefusal(response, cancellationToken)),
            _ => Result.Success(await _app.Read<GetVideoQuery.Response>(response, cancellationToken)),
        };
    }
}
