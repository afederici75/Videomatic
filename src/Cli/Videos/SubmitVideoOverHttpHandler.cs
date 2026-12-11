using System.Net;
using System.Net.Http.Json;

namespace Videomatic.Cli.Videos;

/// <summary>Carries a submission to the app and turns its answer back into the command's result.</summary>
internal sealed class SubmitVideoOverHttpHandler(AppClient app)
    : ICommandHandler<SubmitVideoCommand, Result<SubmitVideoCommand.Response>>
{
    private readonly AppClient _app = app ?? throw new ArgumentNullException(nameof(app));

    public async Task<Result<SubmitVideoCommand.Response>> Handle(
        SubmitVideoCommand command, CancellationToken cancellationToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, VideoRoutes.Videos)
        {
            Content = JsonContent.Create(command),
        };
        // The whole answer, so that one cut short is noticed here.
        using var response = await _app.Send(request, HttpCompletionOption.ResponseContentRead, cancellationToken);
        switch (response.StatusCode)
        {
            case HttpStatusCode.BadRequest:
                return Result.Invalid(
                    new ValidationError(await _app.ReadRefusal(response, cancellationToken)));
            case HttpStatusCode.Conflict:
                return Result.Conflict(await _app.ReadRefusal(response, cancellationToken));
            default:
                return Result.Created(await _app.Read<SubmitVideoCommand.Response>(response, cancellationToken));
        }
    }
}
