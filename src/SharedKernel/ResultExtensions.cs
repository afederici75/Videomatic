namespace Videomatic.SharedKernel;

public static class ResultExtensions
{
    public static bool IsSuccessful(this Ardalis.Result.IResult result) =>
        result.IsOk() || result.IsCreated() || result.IsNoContent();

    /// <summary>Why something was refused, as one text for the person to read.</summary>
    public static string RefusalMessage(this Ardalis.Result.IResult result) => string.Join(
        ' ', result.ValidationErrors.Select(refusal => refusal.ErrorMessage).Concat(result.Errors));
}
