// PROTOTYPE - throwaway.
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Whisper.net;
using Whisper.net.LibraryLoader;

static class Speech
{
    public static WhisperFactory Load(string model)
    {
        RuntimeOptions.RuntimeLibraryOrder = [RuntimeLibrary.Cuda];
        return WhisperFactory.FromPath(model);
    }

    static string Gpu()
    {
        using var p = Process.Start(new ProcessStartInfo("nvidia-smi", "--query-gpu=memory.used --format=csv,noheader,nounits") { RedirectStandardOutput = true })!;
        return p.StandardOutput.ReadToEnd().Trim() + " MiB";
    }

    /// One run; cancelAfter &lt; 0 means run to the end, 0 means cancelled before it starts.
    static async Task<string> Run(WhisperFactory factory, string wave, double cancelAfter, string label, bool quiet = false)
    {
        using var cancel = new CancellationTokenSource();
        var clock = Stopwatch.StartNew();
        double asked = -1, cancelCall = -1;
        var processor = factory.CreateBuilder().WithLanguageDetection().Build();
        await using var audio = File.OpenRead(wave);
        if (cancelAfter == 0) { asked = 0; cancel.Cancel(); }
        var trigger = cancelAfter > 0 ? Task.Run(async () =>
        {
            await Task.Delay(TimeSpan.FromSeconds(cancelAfter), cancel.Token);
            asked = clock.Elapsed.TotalSeconds;
            cancel.Cancel();
            cancelCall = clock.Elapsed.TotalSeconds - asked;
        }) : Task.CompletedTask;
        var text = new StringBuilder();
        var segments = 0;
        var last = TimeSpan.Zero;
        var outcome = "completed";
        var first = -1.0;
        try
        {
            await foreach (var s in processor.ProcessAsync(audio, cancel.Token)) { if (segments == 0) first = clock.Elapsed.TotalSeconds; text.AppendLine(s.Text); segments++; last = s.End; }
        }
        catch (Exception e) { outcome = e.GetType().Name; }
        var threw = clock.Elapsed.TotalSeconds;
        await processor.DisposeAsync();
        var gone = clock.Elapsed.TotalSeconds;
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())))[..12];
        if (cancelAfter > 0) { if (asked < 0) cancel.Cancel(); try { await trigger; } catch (OperationCanceledException) { } }
        if (!quiet)
            Log.Line(asked < 0
                ? $"{label}: {outcome} in {gone:F2} s, {segments} segments to {last:hh\\:mm\\:ss}, first at {first:F2} s, text {hash}, gpu {Gpu()}"
                : $"{label}: {outcome}; asked at {asked:F2} s, Cancel() took {cancelCall * 1000:F0} ms, threw +{(threw - asked) * 1000:F0} ms, stopped +{(gone - asked) * 1000:F0} ms, {segments} segments to {last:hh\\:mm\\:ss}, gpu {Gpu()}");
        return hash;
    }

    /// Where in a run is a cancel slow to take effect, and how does that grow with length?
    public static async Task WindowTest(string model, string longAudio, string shortAudio, string work)
    {
        var shortWave = Path.Combine(work, "short.16k.wav");
        await Work.Decode(shortAudio, shortWave, default);
        var factory = Load(model);
        var baseline = await Run(factory, shortWave, -1, "short baseline");
        foreach (var minutes in new[] { 15, 60, 143 })
        {
            var wave = Path.Combine(work, $"{minutes}.16k.wav");
            var cut = await External.Run("ffmpeg", ["-y", "-loglevel", "error", "-i", longAudio, "-t", $"{minutes * 60}", "-ar", "16000", "-ac", "1", "-c:a", "pcm_s16le", wave], default);
            if (cut.Code != 0) throw new InvalidOperationException(cut.Errors);
            using (var c = new CancellationTokenSource())
            {
                // Full run up to the first segment, to see how long the silent start is.
                var t = Stopwatch.StartNew();
                await using var p = factory.CreateBuilder().WithLanguageDetection().Build();
                await using var a = File.OpenRead(wave);
                try { await foreach (var _ in p.ProcessAsync(a, c.Token)) { Log.Line($"{minutes} min: first segment after {t.Elapsed.TotalSeconds:F2} s"); c.Cancel(); } }
                catch (OperationCanceledException) { }
            }
            foreach (var at in new[] { 0.5, 1, 1.5, 2, 3, 4, 6 })
                await Run(factory, wave, at, $"{minutes} min, cancel at {at} s");
        }
        var longWave = Path.Combine(work, "143.16k.wav");
        for (var i = 0; i < 15; i++)
            await Run(factory, longWave, 1.5 + i * 0.4, $"cycle {i}");
        var after = await Run(factory, shortWave, -1, "short after all", quiet: true);
        Log.Line($"next run: {(after == baseline ? "same text as baseline" : "DIFFERENT text")}, gpu {Gpu()}");

        foreach (var at in new[] { 2.5, 3.0 })
        {
            try
            {
                using var c = new CancellationTokenSource(TimeSpan.FromSeconds(at));
                using var processor = factory.CreateBuilder().WithLanguageDetection().Build();
                await using var audio = File.OpenRead(longWave);
                await foreach (var _ in processor.ProcessAsync(audio, c.Token)) { }
            }
            catch (Exception e) { Log.Line($"plain using, cancel at {at} s: {e.GetType().Name}: {e.Message}"); }
            after = await Run(factory, shortWave, -1, "short after", quiet: true);
            Log.Line($"next run: {(after == baseline ? "same text as baseline" : "DIFFERENT text")}, gpu {Gpu()}");
        }
        factory.Dispose();
        foreach (var f in Directory.GetFiles(work, "*.wav")) File.Delete(f);
        Log.Line($"factory disposed; gpu {Gpu()}");
    }

    public static async Task CancelTest(string model, string longAudio, string shortAudio, string work)
    {
        var longWave = Path.Combine(work, "long.16k.wav");
        var shortWave = Path.Combine(work, "short.16k.wav");

        using (var c = new CancellationTokenSource(300))
        {
            try { await Work.Decode(longAudio, longWave, c.Token); Log.Line("decode: finished before the cancel"); }
            catch (OperationCanceledException) { Log.Line($"decode cancelled; others: {External.Others()}; files: {External.Files(work)}"); }
        }
        var decode = Stopwatch.StartNew();
        await Work.Decode(longAudio, longWave, default);
        await Work.Decode(shortAudio, shortWave, default);
        Log.Line($"decoded both in {decode.Elapsed.TotalSeconds:F1} s; gpu {Gpu()}");

        var load = Stopwatch.StartNew();
        var factory = Load(model);
        Log.Line($"model loaded in {load.Elapsed.TotalSeconds:F1} s ({RuntimeOptions.LoadedLibrary}); gpu {Gpu()}");
        var baseline = await Run(factory, shortWave, -1, "short baseline 1");
        await Run(factory, shortWave, -1, "short baseline 2");

        async Task Check(string after)
        {
            var hash = await Run(factory, shortWave, -1, "  short after " + after, quiet: true);
            Log.Line($"  next run after {after}: {(hash == baseline ? "same text as baseline" : "DIFFERENT text " + hash)}, gpu {Gpu()}");
        }

        await Run(factory, longWave, 0, "cancelled before start");
        await Check("pre-cancel");
        foreach (var at in new[] { 0.05, 0.3, 1, 3, 10, 30, 60 })
        {
            await Run(factory, longWave, at, $"long, cancel at {at} s");
            await Check($"cancel at {at} s");
        }

        var random = new Random(1);
        var worst = 0.0;
        for (var i = 0; i < 40; i++)
        {
            var at = 0.05 + random.NextDouble() * 1.5;
            var t = Stopwatch.StartNew();
            await Run(factory, longWave, at, "cycle", quiet: true);
            worst = Math.Max(worst, t.Elapsed.TotalSeconds - at);
        }
        Log.Line($"40 quick cancels: worst stop about {worst * 1000:F0} ms including setup; gpu {Gpu()}");
        await Check("40 cancels");
        await Run(factory, longWave, -1, "long to the end, after all cancels");

        // What a plain "using" does when cancelled.
        try
        {
            using var c = new CancellationTokenSource(1000);
            using var processor = factory.CreateBuilder().WithLanguageDetection().Build();
            await using var audio = File.OpenRead(longWave);
            await foreach (var _ in processor.ProcessAsync(audio, c.Token)) { }
        }
        catch (Exception e) { Log.Line($"plain using: {e.GetType().Name}: {e.Message}"); }
        await Check("plain using");

        factory.Dispose();
        Log.Line($"factory disposed; gpu {Gpu()}; others: {External.Others()}");
        File.Delete(longWave);
        File.Delete(shortWave);
    }
}
