using System.Net;

namespace Videomatic.Cli.Videos;

/// <summary>Carries a submission to the app and turns its answer back into the command's result.</summary>
internal sealed class SubmitVideoOverHttpHandler(AppClient app)
    : ICommandHandler<SubmitVideoCommand, Result<SubmitVideoCommand.Response>>
{
    private readonly AppClient _app = app ?? throw new ArgumentNullException(nameof(app));

    public async Task<Result<SubmitVideoCommand.Response>> Handle(
        SubmitVideoCommand command, CancellationToken cancellationToken)
    {
        using var response = await _app.Send(
            () => _app.Api.SubmitVideo(command, cancellationToken), cancellationToken);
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
