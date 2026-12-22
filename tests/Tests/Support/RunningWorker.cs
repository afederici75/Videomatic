using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenTelemetry.Trace;
using Videomatic.Application.Videos.Services;
using Videomatic.Domain.Videos.Events;
using Videomatic.SharedKernel.Events;
using Videomatic.Worker;
using InfrastructureRegistration = Videomatic.Infrastructure.DependencyInjection;

namespace Videomatic.Tests.Support;

/// <summary>
/// The real Worker, with the database and Vault of the app it works beside. YouTube is faked
/// unless a path to <c>yt-dlp</c> is given. The audio goes to the folder it is given.
/// </summary>
public sealed class RunningWorker : IAsyncDisposable
{
    private readonly IHost _host;

    private RunningWorker(IHost host) => _host = host;

    /// <summary>The Worker's own services.</summary>
    public IServiceProvider Services => _host.Services;

    public static async Task<RunningWorker> StartAsync(
        string connectionString,
        string vaultPath,
        string audioPath,
        ILoggerProvider logs,
        RecordedTraces traces,
        Action<IServiceCollection>? alsoRegister = null,
        string vaultFolder = "Videomatic",
        FakeProvider? youTube = null,
        string? ytDlpPath = null,
        TimeSpan? renewalInterval = null,
        bool fetchesDetails = false,
        FakeAudioDownloader? audio = null,
        bool downloadsAudio = false)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            EnvironmentName = Environments.Development,
            Configuration = new ConfigurationManager(),
        });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"ConnectionStrings:{InfrastructureRegistration.DatabaseName}"] = connectionString,
            ["Vault:Path"] = vaultPath,
            ["Vault:Folder"] = vaultFolder,
            ["Media:AudioPath"] = audioPath,
            ["YtDlp:Path"] = ytDlpPath,
            // As the development tools set it, so tests see the traces they would.
            ["OTEL_TRACES_SAMPLER"] = "always_on",
        });
        builder.AddWorker();
        // Everything, so a secret cannot hide behind a log level.
        builder.Logging.AddProvider(logs).AddFilter<RecordedLogs>(level => level >= LogLevel.Trace);
        if (ytDlpPath is null)
        {
            builder.Services.Replace(ServiceDescriptor.Singleton<IVideoProvider>(youTube ?? new FakeProvider()));
        }

        if (renewalInterval is { } interval)
        {
            builder.Services.Replace(ServiceDescriptor.Singleton(new EventLaneOptions { RenewalInterval = interval }));
        }

        if (!fetchesDetails)
        {
            foreach (var details in builder.Services
                .Where(descriptor => descriptor.ImplementationType?.Name == DetailsHandlerName).ToList())
            {
                builder.Services.Remove(details);
            }
        }

        if (ytDlpPath is null)
        {
            builder.Services.Replace(ServiceDescriptor.Singleton<IAudioDownloader>(audio ?? new FakeAudioDownloader(audioPath)));
        }

        if (!downloadsAudio)
        {
            foreach (var download in builder.Services
                .Where(descriptor => descriptor.ImplementationType?.Name == DownloadHandlerName).ToList())
            {
                builder.Services.Remove(download);
            }
        }

        // So that the event of a new Video has a handler to watch.
        builder.Services.AddTransient<MediatR.INotificationHandler<VideoImportStartedEvent>, ImportStartedHandler>();
        alsoRegister?.Invoke(builder.Services);
        var host = builder.Build();
        await host.StartAsync();
        return new RunningWorker(host);
    }

    private const string DetailsHandlerName = "FetchDetailsHandler";
    private const string DownloadHandlerName = "DownloadAudioHandler";

    public async ValueTask DisposeAsync()
    {
        await _host.StopAsync();
        _host.Dispose();
    }
}
