using Microsoft.Extensions.Options;

namespace Videomatic.Infrastructure.Vault;

/// <summary>Has the options' validator run when the app starts.</summary>
internal sealed class ValidateVaultOptions(IValidator<VaultOptions> validator) : IValidateOptions<VaultOptions>
{
    private readonly IValidator<VaultOptions> _validator = validator ?? throw new ArgumentNullException(nameof(validator));

    public ValidateOptionsResult Validate(string? name, VaultOptions options)
    {
        var result = _validator.Validate(options);
        return result.IsValid
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(result.Errors.Select(error => error.ErrorMessage));
    }
}
