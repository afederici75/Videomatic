using Videomatic.Application.Videos.Commands;
using Videomatic.Application.Videos.Queries;
using Videomatic.Domain.Videos.ValueObjects;

namespace Videomatic.Api.Videos;

public static class VideoEndpoints
{
    private const string Route = "/videos";
    private const string OneRoute = Route + "/{id:int}";

    public static IEndpointRouteBuilder MapVideoEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost(
            Route,
            async (SubmitVideoCommand command, ISender sender, CancellationToken cancellationToken) =>
                (await sender.Send(command, cancellationToken)).ToHttpResult());
        endpoints.MapGet(
            Route,
            (string? video, ISender sender, CancellationToken cancellationToken) =>
                sender.Send(new ListVideosQuery(video), cancellationToken));
        endpoints.MapGet(
            OneRoute,
            async (int id, ISender sender, CancellationToken cancellationToken) =>
                (await sender.Send(new GetVideoQuery(new VideoId(id)), cancellationToken)).ToHttpResult());
        return endpoints;
    }
}
