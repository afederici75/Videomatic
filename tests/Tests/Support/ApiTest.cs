using Videomatic.Infrastructure;
using Videomatic.Infrastructure.Configuration;

namespace Videomatic.Tests.Support;

/// <summary>A test against a running app, with the config folder and Vault it was given.</summary>
public abstract class ApiTest(PostgresContainer postgres) : IAsyncLifetime
{
    private readonly PostgresContainer _postgres = postgres ?? throw new ArgumentNullException(nameof(postgres));
    private readonly TemporaryFolder _config = new();
    private string? _connectionString;
    private RunningApp? _app;
    private HttpClient? _client;

    protected static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    protected RunningApp App => _app!;

    /// <summary>The API of the app that is running now, asked as the person.</summary>
    protected Library Library => new(_client!);

    protected string ConfigPath => _config.Path;

    protected string ConnectionString => _connectionString!;

    protected TestVault Vault { get; } = new();

    protected FakeProvider YouTube { get; } = new();

    protected SkippingTimeProvider Time { get; } = new();

    protected WorkerOptions Workers { get; } = RunningAppSettings.QuickWorkers();

    protected RecordedLogs Logs { get; } = new();

    protected RecordedTraces Traces { get; } = new();

    protected string AccessTokenFile => Path.Combine(ConfigPath, ConfigFolder.AccessTokenFileName);

    protected string AccessToken => File.ReadAllText(AccessTokenFile).Trim();

    protected RunningAppSettings Settings => new()
    {
        ConnectionString = ConnectionString,
        ConfigPath = ConfigPath,
        VaultPath = Vault.Path,
        Logs = Logs,
        Traces = Traces,
        Time = Time,
        Provider = YouTube,
        Workers = Workers,
    };

    public virtual ValueTask InitializeAsync()
    {
        _connectionString = _postgres.NewDatabaseConnectionString();
        // There already, as in a Vault the app has used before.
        Directory.CreateDirectory(Vault.At("Videomatic/Videos"));
        StartApp();
        return ValueTask.CompletedTask;
    }

    protected void StartApp(int port = 0)
    {
        _app = RunningApp.Start(Settings with { Port = port });
        _client = _app.CreateClient(AccessToken);
    }

    protected async Task StopApp()
    {
        _client?.Dispose();
        _client = null;
        if (_app is not null)
        {
            await _app.DisposeAsync();
            _app = null;
        }
    }

    /// <summary>Stops the app and starts it again over the same config folder, database and Vault.</summary>
    protected async Task RestartApp()
    {
        await StopApp();
        StartApp();
    }

    public virtual async ValueTask DisposeAsync()
    {
        await StopApp();
        Vault.Dispose();
        _config.Dispose();
        GC.SuppressFinalize(this);
    }
}
