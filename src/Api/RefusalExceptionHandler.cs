using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;

namespace Videomatic.Api;

/// <summary>Answers a request that was refused by exception, in one place for every endpoint.</summary>
internal sealed class RefusalExceptionHandler : IExceptionHandler
{
    // Videos are all that can be added twice so far.
    private const string DuplicateMessage = "Already in the library.";

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var (status, detail) = exception switch
        {
            ValidationException refusal => (
                StatusCodes.Status400BadRequest,
                string.Join(' ', refusal.Errors.Select(error => error.ErrorMessage))),
            DuplicateException => (StatusCodes.Status409Conflict, DuplicateMessage),
            _ => (StatusCodes.Status500InternalServerError, string.Empty),
        };
        if (status == StatusCodes.Status500InternalServerError)
        {
            return false;
        }

        await Results.Problem(detail, statusCode: status).ExecuteAsync(httpContext);
        return true;
    }
}
