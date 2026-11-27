namespace Videomatic.SharedKernel;

public static class ResultExtensions
{
    public static bool IsSuccessful(this Ardalis.Result.IResult result) =>
        result.IsOk() || result.IsCreated() || result.IsNoContent();

    /// <summary>
    /// A step's refusal as the outcome of the whole command, keeping how it ended, which decides what
    /// happens next.
    /// </summary>
    /// <exception cref="InvalidOperationException">It was not one a command can pass on.</exception>
    public static Result ToRefusal(this Ardalis.Result.IResult result) => result.Status switch
    {
        ResultStatus.Invalid => Result.Invalid(result.ValidationErrors),
        ResultStatus.Unavailable => Result.Unavailable([.. result.Errors]),
        ResultStatus.Error => Result.Error(result.RefusalMessage()),
        _ => throw new InvalidOperationException($"No refusal is passed on for {result.Status}."),
    };

    /// <summary>Why something was refused, as one text for the person to read.</summary>
    public static string RefusalMessage(this Ardalis.Result.IResult result) => string.Join(
        ' ', result.ValidationErrors.Select(refusal => refusal.ErrorMessage).Concat(result.Errors));
}
