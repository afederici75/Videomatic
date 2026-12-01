using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OpenTelemetry.Trace;
using Videomatic.Application;
using Videomatic.Application.Videos;
using Videomatic.Infrastructure;
using Videomatic.Infrastructure.Configuration;
using InfrastructureRegistration = Videomatic.Infrastructure.DependencyInjection;

namespace Videomatic.Tests.Support;

/// <summary>
/// The real app, listening on a real port, with its own config folder, database and Vault. YouTube is
/// faked unless a path to <c>yt-dlp</c> is given.
/// </summary>
public sealed class RunningApp : IAsyncDisposable
{
    private readonly WebApplicationFactory<Program> _factory;

    private RunningApp(WebApplicationFactory<Program> factory) => _factory = factory;

    public Uri Address => _factory.ClientOptions.BaseAddress;

    /// <summary>The running app's own services.</summary>
    public IServiceProvider Services => _factory.Services;

    public static RunningApp Start(
        string connectionString,
        TemporaryFolder configFolder,
        string vaultPath,
        ILoggerProvider logs,
        RecordedTraces traces,
        Action<IServiceCollection>? alsoRegister = null,
        string vaultFolder = "Videomatic",
        bool runsJobs = false,
        FakeProvider? youTube = null,
        string? ytDlpPath = null)
    {
        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .UseSetting(ConfigFolder.PathSetting, configFolder.Path)
            .UseSetting($"ConnectionStrings:{InfrastructureRegistration.DatabaseName}", connectionString)
            .UseSetting("Vault:Path", vaultPath)
            .UseSetting("Vault:Folder", vaultFolder)
            .UseSetting("YtDlp:Path", ytDlpPath)
            // Any free port, on this machine only, whatever the settings file says.
            .UseSetting(WebHostDefaults.ServerUrlsKey, "http://127.0.0.1:0")
            // As the development tools set it, so tests see the traces they would.
            .UseSetting("OTEL_TRACES_SAMPLER", "always_on")
            // Everything, so a secret cannot hide behind a log level.
            .ConfigureLogging(logging => logging
                .AddProvider(logs)
                .AddFilter<RecordedLogs>(level => level >= LogLevel.Trace))
            .ConfigureTestServices(services =>
            {
                services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddProcessor(traces));
                if (!runsJobs)
                {
                    RemoveJobWorkers(services);
                }

                if (ytDlpPath is null)
                {
                    services.Replace(ServiceDescriptor.Singleton<IVideoDetailsFetcher>(youTube ?? new FakeProvider()));
                }

                alsoRegister?.Invoke(services);
            }));
        factory.UseKestrel();
        factory.StartServer();
        return new RunningApp(factory);
    }

    /// <summary>A client that sends nothing to say who it is.</summary>
    public HttpClient CreateAnonymousClient() => new() { BaseAddress = Address };

    public HttpClient CreateClient(string accessToken)
    {
        var client = CreateAnonymousClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }

    public ValueTask DisposeAsync() => _factory.DisposeAsync();

    // Otherwise a Job would run while a test is still arranging it. The workers are what the application
    // itself runs in the background.
    private static void RemoveJobWorkers(IServiceCollection services)
    {
        var workers = services
            .Where(service => service.ServiceType == typeof(IHostedService)
                && service.ImplementationType?.Assembly == ApplicationAssembly.Instance)
            .ToList();
        foreach (var worker in workers)
        {
            services.Remove(worker);
        }
    }
}
