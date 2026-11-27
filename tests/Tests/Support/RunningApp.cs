using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Logging;
using OpenTelemetry.Trace;

namespace Videomatic.Tests.Support;

/// <summary>The real app, listening on a real port, with its own config folder and database.</summary>
public sealed class RunningApp : IAsyncDisposable
{
    private readonly WebApplicationFactory<Program> _factory;

    private RunningApp(WebApplicationFactory<Program> factory) => _factory = factory;

    public Uri Address => _factory.ClientOptions.BaseAddress;

    public static RunningApp Start(
        string connectionString,
        TemporaryFolder configFolder,
        ILoggerProvider? logs = null,
        RecordedTraces? traces = null)
    {
        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .UseSetting("VIDEOMATIC_CONFIG", configFolder.Path)
            .UseSetting("ConnectionStrings:videomatic", connectionString)
            // Any free port, on this machine only, whatever the settings file says.
            .UseSetting(WebHostDefaults.ServerUrlsKey, "http://127.0.0.1:0")
            // As the development tools set it, so tests see the traces they would.
            .UseSetting("OTEL_TRACES_SAMPLER", "always_on")
            .ConfigureLogging(logging =>
            {
                if (logs is not null)
                {
                    // Everything, so a secret cannot hide behind a log level.
                    logging.AddProvider(logs).AddFilter<RecordedLogs>(level => level >= LogLevel.Trace);
                }
            })
            .ConfigureTestServices(services =>
            {
                if (traces is not null)
                {
                    services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.AddProcessor(traces));
                }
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
}
