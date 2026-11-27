using FluentValidation;

namespace Videomatic.SharedKernel;

public static class RefusalExtensions
{
    /// <summary>
    /// Whether an exception says that a request was refused, which is an expected outcome and not a
    /// crash, and which outcome that is.
    /// </summary>
    public static bool IsRefusal(this Exception exception, out ResultStatus outcome)
    {
        (var refused, outcome) = exception switch
        {
            ValidationException => (true, ResultStatus.Invalid),
            DuplicateException => (true, ResultStatus.Conflict),
            _ => (false, ResultStatus.Error),
        };
        return refused;
    }
}
