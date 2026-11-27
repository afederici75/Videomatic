using System.Net;
using System.Net.Http.Json;

namespace Videomatic.Cli.Videos;

/// <summary>Carries a submission to the app and turns its answer back into the command's result.</summary>
internal sealed class SubmitVideoOverHttpHandler(AppClient app)
    : ICommandHandler<SubmitVideoCommand, Result<SubmitVideoResponse>>
{
    private readonly AppClient _app = app;

    public async Task<Result<SubmitVideoResponse>> Handle(
        SubmitVideoCommand command, CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, VideoRoutes.Videos)
        {
            Content = JsonContent.Create(command),
        };
        // The whole answer, so that one cut short is noticed here.
        using var response = await _app.Send(request, HttpCompletionOption.ResponseContentRead, cancellationToken);
        if (response.StatusCode == HttpStatusCode.BadRequest)
        {
            var problem = await _app.Read<Problem>(response, cancellationToken);
            return problem.Detail is { } detail
                ? Result.Invalid(new ValidationError(detail))
                : throw _app.Unexpected(response);
        }

        var video = await _app.Read<SubmitVideoResponse>(response, cancellationToken);
        return response.StatusCode == HttpStatusCode.Created ? Result.Created(video) : Result.Success(video);
    }
}
