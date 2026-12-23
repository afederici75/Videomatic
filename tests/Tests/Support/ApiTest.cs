using System.Buffers.Text;
using System.Security.Cryptography;
using Microsoft.Extensions.DependencyInjection;
using Videomatic.Application.Videos.Services;
using Videomatic.Domain.Videos;
using Videomatic.Domain.Videos.Enumerations;
using Videomatic.Domain.Videos.ValueObjects;
using Videomatic.SharedKernel.CQRS;

namespace Videomatic.Tests.Support;

/// <summary>A test against a running app, with the Access token and Vault it was given.</summary>
public abstract class ApiTest(PostgresContainer postgres) : IAsyncLifetime
{
    private readonly PostgresContainer _postgres = postgres ?? throw new ArgumentNullException(nameof(postgres));
    private string? _connectionString;
    private RunningApp? _app;
    private RunningWorker? _worker;
    private FakeAudioDownloader? _audioFiles;

    protected static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    protected RunningApp App => _app!;

    /// <summary>The Worker, if the test has one.</summary>
    protected RunningWorker Worker => _worker!;

    protected TestVault Vault { get; } = new();

    protected string ConnectionString => _connectionString!;

    protected RecordedLogs Logs { get; } = new();

    protected RecordedTraces Traces { get; } = new();

    protected FakeProvider YouTube { get; } = new();

    /// <summary>The folder the Worker puts audio in.</summary>
    protected TemporaryFolder Audio { get; } = new();

    /// <summary>Stands in for YouTube's audio.</summary>
    protected FakeAudioDownloader AudioFiles => _audioFiles ??= new FakeAudioDownloader(Audio.Path);

    /// <summary>The Access token the app was started with.</summary>
    protected string AccessToken { get; private set; } = NewAccessToken();

    /// <summary>The program the app asks YouTube with. None, and YouTube is faked.</summary>
    protected virtual string? YtDlpPath => null;

    /// <summary>Writes the Video note of a video, from what the Provider says about it.</summary>
    protected async Task<NoteLocation> WriteNoteAsync(string address)
    {
        var providerVideoId = ProviderVideoId.Parse(address);
        var details = await YouTube.FetchDetailsAsync(providerVideoId, Cancellation);
        return await WriteNoteAsync(providerVideoId, details.Value);
    }

    private async Task<NoteLocation> WriteNoteAsync(ProviderVideoId providerVideoId, VideoDetails details)
    {
        var note = await App.Services.GetRequiredService<IVault>()
            .CreateNoteAsync(providerVideoId, details, Cancellation);
        Assert.True(note.IsSuccess, string.Join(' ', note.Errors));
        return note.Value;
    }

    /// <summary>A Video whose details are in its note, as the details Job leaves it.</summary>
    protected async Task<NoteLocation> AddWithNoteAsync(string youTubeId)
    {
        var providerVideoId = ProviderVideoId.Parse(youTubeId);
        var id = await AddAsync(Video.Create(providerVideoId, TimeProvider.System));
        var details = (await YouTube.FetchDetailsAsync(providerVideoId, Cancellation)).Value;
        var note = await WriteNoteAsync(providerVideoId, details);
        await ChangeAsync(id, video =>
        {
            video.JobClaimed(JobKind.Details, TimeProvider.System);
            video.DetailsFetched(details, note, TimeProvider.System);
        });
        return note;
    }

    public async ValueTask InitializeAsync()
    {
        _connectionString = _postgres.NewDatabaseConnectionString();
        await StartAsync();
    }

    /// <summary>Stops the app and its Worker and starts them again over the same database.</summary>
    /// <param name="newAccessToken">Whether the app starts with another Access token.</param>
    protected async Task RestartAppAsync(bool newAccessToken = false)
    {
        await StopAsync();
        if (newAccessToken)
        {
            AccessToken = NewAccessToken();
        }

        await StartAsync();
    }

    /// <summary>
    /// Whether the Worker runs beside the app, publishing the saved events to their handlers. A test that reads
    /// them itself says no, so that the Worker does not take them first.
    /// </summary>
    protected virtual bool RunsWorker => true;

    /// <summary>
    /// Whether the Worker fetches the details of a created Video. Most tests leave it, so that they see only what
    /// they set up, and a Video stays as it was created.
    /// </summary>
    protected virtual bool FetchesDetails => false;

    /// <summary>
    /// Whether the Worker downloads the audio of a Video whose details are fetched. Most tests leave it, so that
    /// a Video stays as it was set up.
    /// </summary>
    protected virtual bool DownloadsAudio => false;

    /// <summary>How often the Worker renews the lease of a slow handler's work.</summary>
    protected virtual TimeSpan? RenewalInterval => null;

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
        await StopAsync();

        Vault.Dispose();
        Audio.Dispose();
        GC.SuppressFinalize(this);
    }

    private async Task StopAsync()
    {
        // The Worker first, as it may still be saving what it did for the app.
        if (_worker is not null)
        {
            await _worker.DisposeAsync();
            _worker = null;
        }

        if (_app is not null)
        {
            await _app.DisposeAsync();
            _app = null;
        }
    }

    // The app first: the Worker's migrations are the app's.
    private async Task StartAsync()
    {
        _app = RunningApp.Start(
            ConnectionString, AccessToken, Vault.Path, Logs, Traces, Register, youTube: YouTube, ytDlpPath: YtDlpPath);
        if (RunsWorker)
        {
            _worker = await RunningWorker.StartAsync(
                ConnectionString, Vault.Path, Audio.Path, Logs, Traces, Register, youTube: YouTube,
                ytDlpPath: YtDlpPath, renewalInterval: RenewalInterval, fetchesDetails: FetchesDetails,
                audio: AudioFiles, downloadsAudio: DownloadsAudio);
        }
    }

    private static string NewAccessToken() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
}
