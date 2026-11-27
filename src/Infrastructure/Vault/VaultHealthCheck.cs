using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Videomatic.Infrastructure.Vault;

/// <summary>Shows on the dashboard whether the Vault is within reach, and why not.</summary>
internal sealed class VaultHealthCheck(IVault vault) : IHealthCheck
{
    private readonly IVault _vault = vault ?? throw new ArgumentNullException(nameof(vault));

    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var vault = _vault.Check();
        return Task.FromResult(vault.IsSuccessful()
            ? HealthCheckResult.Healthy()
            : HealthCheckResult.Unhealthy(vault.RefusalMessage()));
    }
}
