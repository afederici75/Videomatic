using Videomatic.Application.Videos.Commands;
using Videomatic.Application.Videos.Queries;

namespace Videomatic.Api.Videos;

public static class VideoEndpoints
{
    private const string Route = "/videos";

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
        return endpoints;
    }
}
