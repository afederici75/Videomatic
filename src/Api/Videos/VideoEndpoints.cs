using Videomatic.Application.Videos;
using Videomatic.SharedKernel.Messaging;

namespace Videomatic.Api.Videos;

public static class VideoEndpoints
{
    private const string Route = "/videos";

    public static IEndpointRouteBuilder MapVideoEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(Route, ListVideos);
        endpoints.MapPost(Route, SubmitVideo);
        return endpoints;
    }

    private static async Task<IResult> SubmitVideo(
        SubmitVideoRequest request, ISender sender, CancellationToken cancellationToken)
    {
        var result = await sender.Send(new SubmitVideoCommand(request.Address ?? string.Empty), cancellationToken);
        if (!result.IsSuccess)
        {
            return Results.Problem(
                string.Join(' ', result.ValidationErrors.Select(error => error.ErrorMessage)),
                statusCode: StatusCodes.Status400BadRequest);
        }

        return Results.Json(
            VideoResponse.From(result.Value.Video),
            statusCode: result.Value.IsNew ? StatusCodes.Status201Created : StatusCodes.Status200OK);
    }

    private static async Task<IEnumerable<VideoResponse>> ListVideos(ISender sender, CancellationToken cancellationToken) =>
        (await sender.Send(new ListVideosQuery(), cancellationToken)).Select(VideoResponse.From);
}
