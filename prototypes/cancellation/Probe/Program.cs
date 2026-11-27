// PROTOTYPE - throwaway.
using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

string Env(string name, string fallback) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } v ? v : fallback;
var model = Env("MODEL", "/models/ggml-large-v3-turbo.bin");
var media = Env("MEDIA", "/media");
var work = Env("WORKDIR", "/work");
Directory.CreateDirectory(work);

switch (args[0])
{
    case "cancel":
        await Speech.CancelTest(model, $"{media}/long.mp3", $"{media}/short.mp3", work);
        break;

    case "window":
        await Speech.WindowTest(model, $"{media}/long.mp3", $"{media}/short.mp3", work);
        break;

    // download <seconds before cancel, 0 = none> <rate, 0 = unlimited>
    case "download":
    {
        var after = double.Parse(args[1], System.Globalization.CultureInfo.InvariantCulture);
        using var c = new CancellationTokenSource();
        if (after > 0) c.CancelAfter(TimeSpan.FromSeconds(after));
        Log.Line($"start (pid {Environment.ProcessId}); files: {External.Files(work)}");
        _ = Task.Run(async () => { while (true) { await Task.Delay(1000); Log.Line($"  others: {External.Others()}; files: {External.Files(work)}"); } });
        var clock = Stopwatch.StartNew();
        try
        {
            var path = await Work.Download(Env("URL", ""), work, args[2], c.Token);
            Log.Line($"downloaded in {clock.Elapsed.TotalSeconds:F1} s: {Path.GetFileName(path)}, {await Work.Seconds(path):F1} s of audio");
        }
        catch (OperationCanceledException) { Log.Line($"cancelled, returned at {clock.Elapsed.TotalSeconds:F2} s"); }
        catch (InvalidOperationException e) { Log.Line("FAILED: " + e.Message); }
        await Task.Delay(1500);
        Log.Line($"end; others: {External.Others()}; files: {External.Files(work)}");
        break;
    }

    // A hosted app doing one piece of work (JOB = transcribe | download | load), to be stopped or killed from outside.
    case "serve":
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Logging.SetMinimumLevel(LogLevel.Warning);
        builder.Services.AddHostedService(p => new Job(p.GetRequiredService<IHostApplicationLifetime>(), Env("JOB", "transcribe"), model, media, work, Env("URL", ""), Env("RATE", "100K")));
        await builder.Build().RunAsync();
        Log.Line($"host exited; others: {External.Others()}; files: {External.Files(work)}");
        break;
    }
}

sealed class Job(IHostApplicationLifetime life, string job, string model, string media, string work, string url, string rate) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stopping)
    {
        await Task.Yield();
        var asked = new Stopwatch();
        life.ApplicationStopping.Register(() => { asked.Start(); Log.Line("stop asked"); });
        Log.Line($"{job} start (pid {Environment.ProcessId}); others: {External.Others()}; files: {External.Files(work)}");
        var wave = Path.Combine(work, "job.16k.wav");
        try
        {
            if (job == "download")
            {
                var path = await Work.Download(url, work, rate, stopping);
                Log.Line($"downloaded {await Work.Seconds(path):F1} s of audio");
            }
            else
            {
                await Work.Decode($"{media}/long.mp3", wave, stopping);
                Log.Line("decoded");
                using var factory = Speech.Load(model);
                await using var processor = factory.CreateBuilder().WithLanguageDetection().Build();
                await using var audio = File.OpenRead(wave);
                var n = 0;
                await foreach (var s in processor.ProcessAsync(audio, stopping))
                    if (n++ % 200 == 0) Log.Line($"at {s.End:hh\\:mm\\:ss}");
                Log.Line($"transcribed, {n} segments");
            }
        }
        catch (OperationCanceledException) { Log.Line($"work cancelled +{asked.ElapsedMilliseconds} ms"); }
        catch (InvalidOperationException e) { Log.Line("FAILED: " + e.Message); }
        finally
        {
            File.Delete(wave);
            Log.Line($"cleaned up +{asked.ElapsedMilliseconds} ms");
        }
        life.StopApplication();
    }
}
