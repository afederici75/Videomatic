using Ardalis.Result;
using Ardalis.Result.AspNetCore;
using HttpResult = Microsoft.AspNetCore.Http.IResult;

namespace Videomatic.Api;

internal static class ResultHttpExtensions
{
    /// <summary>As the library's mapping, except that a refusal is sent as problem details.</summary>
    public static HttpResult ToHttpResult<T>(this Result<T> result) => result.Status switch
    {
        ResultStatus.Invalid => Results.Problem(result.RefusalMessage(), statusCode: StatusCodes.Status400BadRequest),
        ResultStatus.NotFound => Results.Problem(result.RefusalMessage(), statusCode: StatusCodes.Status404NotFound),
        ResultStatus.Conflict => Results.Problem(result.RefusalMessage(), statusCode: StatusCodes.Status409Conflict),
        _ => result.ToMinimalApiResult(),
    };
}
