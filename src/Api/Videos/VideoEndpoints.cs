using Videomatic.Domain.Videos.ValueObjects;
using Videomatic.Application.Videos.Commands;
using Videomatic.Application.Videos.Queries;

namespace Videomatic.Api.Videos;

public static class VideoEndpoints
{
    private const string Route = "/videos";
    private const string OneRoute = "/videos/{id:int}";

    public static IEndpointRouteBuilder MapVideoEndpoints(this IEndpointRouteBuilder endpoints)
    {
        // POST /videos
        endpoints.MapPost(
            Route,
            async (SubmitVideoCommand command, ISender sender, CancellationToken cancellationToken) =>
                (await sender.Send(command, cancellationToken)).ToHttpResult())
            .Produces<SubmitVideoCommand.Response>(StatusCodes.Status201Created)
            .Produces<SubmitVideoCommand.Response>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict);
        // GET /videos
        endpoints.MapGet(
            Route,
            async (ISender sender, CancellationToken cancellationToken) =>
                (await sender.Send(new ListVideosQuery(), cancellationToken)).ToHttpResult())
            .Produces<IReadOnlyList<ListVideosQuery.Item>>();
        // GET /videos/{id}
        endpoints.MapGet(
            OneRoute,
            async (int id, ISender sender, CancellationToken cancellationToken) =>
                (await sender.Send(new GetVideoQuery(new VideoId(id)), cancellationToken)).ToHttpResult())
            .Produces<GetVideoQuery.Response>()
            .ProducesProblem(StatusCodes.Status404NotFound);
        return endpoints;
    }
}
