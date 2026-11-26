// PROTOTYPE: throwaway. Do the default HTTP timeouts cut off long model calls and downloads?
using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.Http.Resilience;

namespace Proto.Host;

public static class HttpCheck
{
    public static async Task Run()
    {
        var hits = new ConcurrentDictionary<string, int>();
        var web = WebApplication.CreateBuilder();
        web.Logging.ClearProviders();
        web.WebHost.UseUrls("http://127.0.0.1:55440");
        await using var app = web.Build();
        // slow: nothing is sent until the answer is ready (a model call).
        app.Map("/slow/{seconds}", async (int seconds, string id, CancellationToken ct) =>
        {
            hits.AddOrUpdate(id, 1, (_, n) => n + 1);
            await Task.Delay(TimeSpan.FromSeconds(seconds), ct);
            return "done";
        });
        // drip: headers at once, then data for a long time (a download).
        app.Map("/drip/{seconds}", async (int seconds, string id, HttpResponse res, CancellationToken ct) =>
        {
            hits.AddOrUpdate(id, 1, (_, n) => n + 1);
            for (var i = 0; i < seconds; i++)
            {
                await res.WriteAsync(".", ct);
                await res.Body.FlushAsync(ct);
                await Task.Delay(1000, ct);
            }
        });
        await app.StartAsync();

        var clients = new (string Name, HttpClient Client)[]
        {
            ("plain HttpClient", new HttpClient()),
            ("service defaults", Make(_ => { })),
            ("long-call client", Make(b =>
            {
#pragma warning disable EXTEXP0001
                b.RemoveAllResilienceHandlers();
#pragma warning restore EXTEXP0001
                b.ConfigureHttpClient(c => c.Timeout = Timeout.InfiniteTimeSpan);
            })),
        };
        var calls = new (string Name, HttpMethod Method, string Path, bool Stream)[]
        {
            ("POST answer after 45s", HttpMethod.Post, "/slow/45", false),
            ("POST answer after 130s", HttpMethod.Post, "/slow/130", false),
            ("GET streamed for 130s", HttpMethod.Get, "/drip/130", true),
            ("GET buffered for 130s", HttpMethod.Get, "/drip/130", false),
        };
        var results = await Task.WhenAll(
            from c in clients
            from call in calls
            select Try(c.Name, c.Client, call.Name, call.Method, call.Path, call.Stream));
        foreach (var r in results) Console.WriteLine(r);

        async Task<string> Try(string clientName, HttpClient client, string callName, HttpMethod method, string path, bool stream)
        {
            var id = Guid.NewGuid().ToString("N");
            var watch = Stopwatch.StartNew();
            string outcome;
            try
            {
                using var req = new HttpRequestMessage(method, $"http://127.0.0.1:55440{path}?id={id}");
                using var res = await client.SendAsync(req, stream ? HttpCompletionOption.ResponseHeadersRead : HttpCompletionOption.ResponseContentRead);
                var body = await res.Content.ReadAsStringAsync();
                outcome = res.IsSuccessStatusCode ? "ok" : "HTTP " + (int)res.StatusCode;
            }
            catch (Exception e) { outcome = "FAILED " + e.GetType().Name; }
            return $"{clientName,-18} {callName,-24} {outcome,-34} after {watch.Elapsed.TotalSeconds,5:0}s  server called {hits.GetValueOrDefault(id)}x";
        }

        static HttpClient Make(Action<IHttpClientBuilder> change)
        {
            var services = new ServiceCollection();
            services.ConfigureHttpClientDefaults(h => h.AddStandardResilienceHandler()); // what ServiceDefaults does
            change(services.AddHttpClient("c"));
            return services.BuildServiceProvider().GetRequiredService<IHttpClientFactory>().CreateClient("c");
        }
    }
}
