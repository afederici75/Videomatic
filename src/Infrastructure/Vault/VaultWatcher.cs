using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Videomatic.Application.Videos.Commands;
using Videomatic.SharedKernel.UserContext;

namespace Videomatic.Infrastructure.Vault;

/// <summary>
/// Keeps the Vault folder there. When it is found missing, what went with it is submitted again, and
/// only then is it created: until then the folder's absence says there is still something to do.
/// </summary>
internal sealed partial class VaultWatcher(
    IServiceScopeFactory scopes,
    IVault vault,
    WorkerOptions options,
    TimeProvider timeProvider,
    ILogger<VaultWatcher> logger) : BackgroundService
{
    private const string UserName = "vault watcher";

    private readonly IServiceScopeFactory _scopes = scopes ?? throw new ArgumentNullException(nameof(scopes));
    private readonly IVault _vault = vault ?? throw new ArgumentNullException(nameof(vault));
    private readonly WorkerOptions _options = options ?? throw new ArgumentNullException(nameof(options));
    private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    private readonly ILogger<VaultWatcher> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            // An exception escaping here would stop the whole app.
            try
            {
                await KeepFolder(stoppingToken);
                await Task.Delay(_options.VaultCheck, _timeProvider, stoppingToken);
            }
            catch (Exception exception) when (exception.IsStoppingFor(stoppingToken))
            {
                return;
            }
            catch (Exception exception)
            {
                LogFailed(_logger, exception);
                await Task.Delay(_options.VaultCheck, _timeProvider, stoppingToken);
            }
        }
    }

    private async Task KeepFolder(CancellationToken cancellationToken)
    {
        var missing = !_vault.HasVaultFolder() || !_vault.HasNotesFolder();
        // Out of reach, a missing folder says nothing about what is in the Vault.
        if (!missing || !_vault.Check().IsSuccessful())
        {
            return;
        }

        if (!_vault.HasVaultFolder())
        {
            await using var scope = _scopes.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<BackgroundUser>().ActAs(UserName);
            var submitted = await scope.ServiceProvider.GetRequiredService<ISender>()
                .Send(new ResubmitForRemovedVaultFolderCommand(), cancellationToken);
            if (!submitted.IsSuccessful())
            {
                return;
            }
        }

        if (_vault.CreateFolders().IsSuccessful())
        {
            LogCreated(_logger);
        }
    }

    [LoggerMessage(LogLevel.Information, "Created the Vault folder")]
    private static partial void LogCreated(ILogger logger);

    [LoggerMessage(LogLevel.Error, "The Vault folder could not be looked after; trying again")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
