using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Videomatic.Infrastructure.Vault;

/// <summary>
/// Creates the folders the app writes into, whichever are missing, before it does anything else, and
/// refuses to start the app if it cannot write there.
/// </summary>
internal sealed class VaultPreparer(IOptions<VaultOptions> options) : IHostedLifecycleService
{
    private readonly IOptions<VaultOptions> _options = options ?? throw new ArgumentNullException(nameof(options));

    /// <exception cref="InvalidOperationException">The Vault cannot be written.</exception>
    public Task StartingAsync(CancellationToken cancellationToken)
    {
        var vault = _options.Value;
        try
        {
            Directory.CreateDirectory(vault.NotesPath);
            ProveWritable(vault.NotesPath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new InvalidOperationException(
                $"The Vault at {vault.Path} cannot be written: {exception.Message}", exception);
        }

        return Task.CompletedTask;
    }

    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StartedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppingAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task StoppedAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    // Only writing tells for sure.
    private static void ProveWritable(string folder)
    {
        using var written = new FileStream(
            TemporaryFile.NewPathIn(folder),
            new FileStreamOptions
            {
                Mode = FileMode.CreateNew,
                Access = FileAccess.Write,
                Options = FileOptions.DeleteOnClose,
            });
    }
}
