namespace Videomatic.SharedKernel;

public static class ResultExtensions
{
    public static bool IsSuccessful(this Ardalis.Result.IResult result) =>
        result.IsOk() || result.IsCreated() || result.IsNoContent();
}
