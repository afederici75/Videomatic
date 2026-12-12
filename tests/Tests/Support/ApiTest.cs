using Microsoft.Extensions.DependencyInjection;
using Videomatic.Application.Videos.Services;
using Videomatic.Domain.Videos;
using Videomatic.Domain.Videos.ValueObjects;
using Videomatic.Infrastructure.Configuration;
using Videomatic.SharedKernel.CQRS;

namespace Videomatic.Tests.Support;

/// <summary>A test against a running app, with the config folder and Vault it was given.</summary>
public abstract class ApiTest(PostgresContainer postgres) : IAsyncLifetime
{
    private readonly PostgresContainer _postgres = postgres ?? throw new ArgumentNullException(nameof(postgres));
    private readonly TemporaryFolder _config = new();
    private string? _connectionString;
    private RunningApp? _app;

    protected static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    protected RunningApp App => _app!;

    protected string ConfigPath => _config.Path;

    protected TestVault Vault { get; } = new();

    protected string ConnectionString => _connectionString!;

    protected RecordedLogs Logs { get; } = new();

    protected RecordedTraces Traces { get; } = new();

    protected FakeProvider YouTube { get; } = new();

    protected string AccessTokenFile => Path.Combine(ConfigPath, ConfigFolder.AccessTokenFileName);

    protected string AccessToken => File.ReadAllText(AccessTokenFile).Trim();

    /// <summary>The program the app asks YouTube with. None, and YouTube is faked.</summary>
    protected virtual string? YtDlpPath => null;

    /// <summary>Writes the Video note of a video, from what the Provider says about it.</summary>
    protected async Task WriteNoteAsync(string address)
    {
        var providerVideoId = ProviderVideoId.Parse(address);
        var details = await YouTube.FetchDetailsAsync(providerVideoId, Cancellation);
        var note = await App.Services.GetRequiredService<IVault>()
            .CreateNoteAsync(providerVideoId, details.Value, Cancellation);
        Assert.True(note.IsSuccess, string.Join(' ', note.Errors));
    }

    public ValueTask InitializeAsync()
    {
        _connectionString = _postgres.NewDatabaseConnectionString();
        _app = Start();
        return ValueTask.CompletedTask;
    }

    /// <summary>Stops the app and starts it again over the same config folder and database.</summary>
    protected async Task RestartApp()
    {
        await App.DisposeAsync();
        _app = Start();
    }

    /// <summary>
    /// Whether the app publishes the saved events. A test that reads them itself says no, so that the app
    /// does not take them first.
    /// </summary>
    protected virtual bool PublishesEvents => true;

    /// <summary>What a test adds to the app, such as an event handler that misbehaves.</summary>
    protected virtual void Register(IServiceCollection services)
    {
    }

    protected async Task<VideoId> AddAsync(Video video)
    {
        await using var scope = App.Services.CreateAsyncScope();
        var videos = scope.ServiceProvider.GetRequiredService<IRepository<Video>>();
        await videos.AddAsync(video, Cancellation);
        return video.Id;
    }

    /// <summary>
    /// Loads a Video, changes it and saves it, in a scope of its own, so that nothing comes from what an
    /// earlier one tracked.
    /// </summary>
    protected async Task ChangeAsync(VideoId id, Action<Video> change)
    {
        await using var scope = App.Services.CreateAsyncScope();
        var videos = scope.ServiceProvider.GetRequiredService<IRepository<Video>>();
        var video = (await videos.GetByIdAsync(id, Cancellation))!;
        change(video);
        await videos.UpdateAsync(video, Cancellation);
    }

    /// <summary>Loads a Video, changes it and finishes its Delete.</summary>
    protected async Task FinishDeleteAsync(VideoId id, Action<Video> change)
    {
        await using var scope = App.Services.CreateAsyncScope();
        var videos = scope.ServiceProvider.GetRequiredService<IRepository<Video>>();
        var video = (await videos.GetByIdAsync(id, Cancellation))!;
        change(video);
        await videos.DeleteAsync(video, Cancellation);
    }

    /// <summary>The Video as the database has it, if it has it.</summary>
    protected async Task<Video?> FindAsync(VideoId id)
    {
        await using var scope = App.Services.CreateAsyncScope();
        var videos = scope.ServiceProvider.GetRequiredService<IReadRepository<Video>>();
        return await videos.GetByIdAsync(id, Cancellation);
    }

    public virtual async ValueTask DisposeAsync()
    {
        if (_app is not null)
        {
            await _app.DisposeAsync();
        }

        _config.Dispose();
        Vault.Dispose();
        GC.SuppressFinalize(this);
    }

    private void RegisterForTest(IServiceCollection services)
    {
        if (!PublishesEvents)
        {
            var publisher = services.Single(descriptor => descriptor.ImplementationType?.Name == PublisherName);
            services.Remove(publisher);
        }

        Register(services);
    }

    private const string PublisherName = "BackgroundDomainEventPublisherService";

    private RunningApp Start() => RunningApp.Start(
        ConnectionString, _config, Vault.Path, Logs, Traces, RegisterForTest, youTube: YouTube,
        ytDlpPath: YtDlpPath);
}
