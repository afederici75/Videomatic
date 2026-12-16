using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace Videomatic.Tests.Support;

/// <summary>Something answering at an address that behaves as the app should not.</summary>
public sealed class StandInApp : IAsyncDisposable
{
    private readonly WebApplication _app;

    private StandInApp(WebApplication app) => _app = app;

    public Uri Address => new(_app.Urls.First() + "/");

    public static async Task<StandInApp> StartAsync(Action<WebApplication> answers, CancellationToken cancellationToken)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var app = builder.Build();
        answers(app);
        await app.StartAsync(cancellationToken);
        return new StandInApp(app);
    }

    public async ValueTask DisposeAsync()
    {
        // Whatever is still being answered is dropped.
        using var now = new CancellationTokenSource();
        await now.CancelAsync();
        await _app.StopAsync(now.Token);
        await _app.DisposeAsync();
    }
}
