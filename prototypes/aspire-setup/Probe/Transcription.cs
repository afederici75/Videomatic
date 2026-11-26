// PROTOTYPE - throwaway.
using System.Diagnostics;
using Whisper.net;
using Whisper.net.Ggml;
using Whisper.net.LibraryLoader;
using Whisper.net.Logger;

static class Transcription
{
    public static async Task<object> RunAsync(string audio, string runtime, string models, int beam = 0, string? textFile = null)
    {
        var path = Path.Combine(models, "ggml-large-v3-turbo.bin");
        if (!File.Exists(path))
        {
            Directory.CreateDirectory(models);
            await using (var source = await WhisperGgmlDownloader.Default.GetGgmlModelAsync(GgmlType.LargeV3Turbo))
            await using (var target = File.Create(path + ".part"))
                await source.CopyToAsync(target);
            File.Move(path + ".part", path);
        }

        var wave = Path.GetTempFileName() + ".wav";
        var ffmpeg = Process.Start("ffmpeg", ["-y", "-loglevel", "error", "-i", audio, "-ar", "16000", "-ac", "1", "-c:a", "pcm_s16le", wave]);
        await ffmpeg.WaitForExitAsync();

        var native = new List<string>();
        using var log = LogProvider.AddLogger((_, message) =>
        {
            if (message is not null && (message.Contains("CUDA") || message.Contains("Vulkan") || message.Contains("backend") || message.Contains("GPU", StringComparison.OrdinalIgnoreCase)))
                native.Add(message.Trim());
        });

        // One runtime only, so a missing GPU library fails loudly instead of falling back to the processor.
        RuntimeOptions.RuntimeLibraryOrder = [Enum.Parse<RuntimeLibrary>(runtime, ignoreCase: true)];

        var load = Stopwatch.StartNew();
        using var factory = WhisperFactory.FromPath(path);
        var builder = factory.CreateBuilder().WithLanguageDetection();
        if (beam > 0) builder = builder.WithBeamSearchSamplingStrategy(b => b.WithBeamSize(beam));
        await using var processor = builder.Build();
        load.Stop();

        var seconds = (new FileInfo(wave).Length - 44) / 32000.0;
        var work = Stopwatch.StartNew();
        var lines = new List<string>();
        var firstSegment = 0.0;
        await using var stream = File.OpenRead(wave);
        await foreach (var segment in processor.ProcessAsync(stream))
        {
            if (lines.Count == 0) firstSegment = work.Elapsed.TotalSeconds;
            lines.Add(segment.Text.Trim());
        }
        work.Stop();
        File.Delete(wave);
        if (textFile is not null) await File.WriteAllLinesAsync(textFile, lines);

        return new
        {
            requested = runtime,
            loaded = RuntimeOptions.LoadedLibrary?.ToString(),
            beam,
            audioSeconds = Math.Round(seconds),
            loadSeconds = Math.Round(load.Elapsed.TotalSeconds, 1),
            firstSegmentSeconds = Math.Round(firstSegment, 1),
            transcribeSeconds = Math.Round(work.Elapsed.TotalSeconds, 1),
            speed = Math.Round(seconds / work.Elapsed.TotalSeconds, 1),
            segments = lines.Count,
            distinctSegments = lines.Distinct().Count(),
            words = lines.Sum(l => l.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length),
            native = native.Distinct().Take(8)
        };
    }
}
