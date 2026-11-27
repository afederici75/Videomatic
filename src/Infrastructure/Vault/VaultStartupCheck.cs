using Microsoft.Extensions.Hosting;

namespace Videomatic.Infrastructure.Vault;

/// <summary>Refuses to start the app without a Vault it can read and write.</summary>
internal sealed class VaultStartupCheck(VaultSettings settings, IVault vault) : IHostedLifecycleService
{
    private readonly VaultSettings _settings = settings ?? throw new ArgumentNullException(nameof(settings));
    private readonly IVault _vault = vault ?? throw new ArgumentNullException(nameof(vault));

    public Task StartingAsync(CancellationToken cancellationToken)
    {
        if (_settings.Problem() is { } problem)
        {
            throw new InvalidOperationException(problem);
        }

        var vault = _vault.Check();
        return vault.IsSuccessful()
            ? Task.CompletedTask
            : throw new InvalidOperationException(vault.RefusalMessage());
    }

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StartedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
