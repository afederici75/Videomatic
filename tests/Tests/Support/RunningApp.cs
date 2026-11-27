using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Trace;
using Videomatic.Application.Videos;
using Videomatic.Infrastructure;
using Videomatic.Infrastructure.Configuration;
using InfrastructureRegistration = Videomatic.Infrastructure.DependencyInjection;

namespace Videomatic.Tests.Support;

/// <summary>The real app, listening on a real port, with its own config folder, database and Vault.</summary>
public sealed class RunningApp : IAsyncDisposable
{
    private readonly WebApplicationFactory<Program> _factory;

    private RunningApp(WebApplicationFactory<Program> factory) => _factory = factory;

    public Uri Address => _factory.ClientOptions.BaseAddress;

    /// <summary>The running app's own services.</summary>
    public IServiceProvider Services => _factory.Services;

    public static RunningApp Start(RunningAppSettings settings)
    {
        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .UseSetting(ConfigFolder.PathSetting, settings.ConfigPath)
            .UseSetting($"ConnectionStrings:{InfrastructureRegistration.DatabaseName}", settings.ConnectionString)
            .UseSetting("Vault:Path", settings.VaultPath)
            .UseSetting("Vault:Folder", settings.VaultFolder)
            .UseSetting("YtDlp:Path", settings.YtDlpPath)
            // On this machine only, whatever the settings file says; port zero is any free one.
            .UseSetting(WebHostDefaults.ServerUrlsKey, $"http://127.0.0.1:{settings.Port}")
            // As the development tools set it, so tests see the traces they would.
            .UseSetting("OTEL_TRACES_SAMPLER", "always_on")
            // Everything, so a secret cannot hide behind a log level.
            .ConfigureLogging(logging => logging
                .AddProvider(settings.Logs)
                .AddFilter<RecordedLogs>(level => level >= LogLevel.Trace))
            .ConfigureTestServices(services =>
            {
                services.AddSingleton(settings.Time);
                if (settings.Provider is { } provider)
                {
                    services.AddSingleton<IVideoDetailsFetcher>(provider);
                }

                services.AddSingleton(settings.Workers);
                services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddProcessor(settings.Traces));
            }));
        factory.UseKestrel(settings.Port);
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
}
