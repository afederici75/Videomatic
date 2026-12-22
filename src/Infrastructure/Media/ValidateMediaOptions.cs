using Microsoft.Extensions.Options;

namespace Videomatic.Infrastructure.Media;

/// <summary>Has the options' validator run when the Worker starts.</summary>
internal sealed class ValidateMediaOptions(IValidator<MediaOptions> validator) : IValidateOptions<MediaOptions>
{
    private readonly IValidator<MediaOptions> _validator = validator ?? throw new ArgumentNullException(nameof(validator));

    public ValidateOptionsResult Validate(string? name, MediaOptions options)
    {
        var result = _validator.Validate(options);
        return result.IsValid
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(result.Errors.Select(error => error.ErrorMessage));
    }
}
