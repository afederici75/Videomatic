using Ardalis.Result;
using Ardalis.Result.AspNetCore;
using HttpResult = Microsoft.AspNetCore.Http.IResult;

namespace Videomatic.Api;

internal static class ResultHttpExtensions
{
    /// <summary>As the library's mapping, except that a refusal is sent as problem details.</summary>
    public static HttpResult ToHttpResult<T>(this Result<T> result) => result.IsInvalid()
        ? Results.Problem(
            string.Join(' ', result.ValidationErrors.Select(error => error.ErrorMessage)),
            statusCode: StatusCodes.Status400BadRequest)
        : result.ToMinimalApiResult();
}
