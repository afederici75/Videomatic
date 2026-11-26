// PROTOTYPE: throwaway.
using Proto.Application;
using Proto.Domain;

namespace Proto.Host;

public sealed class Settings
{
    public required string Notes { get; init; }
    public TimeSpan Lease { get; init; } = TimeSpan.FromSeconds(Env("LEASE_SECONDS", 60));
    public TimeSpan RetryDelay { get; init; } = TimeSpan.FromSeconds(Env("RETRY_SECONDS", 5));
    /// naive: save a job's outcome once. patient: keep trying while the database is away.
    public bool PatientSave { get; init; } = Environment.GetEnvironmentVariable("SAVE") == "patient";
    public string? CrashAt { get; init; } = Environment.GetEnvironmentVariable("CRASH_AT");
    private static int Env(string name, int fallback) => int.TryParse(Environment.GetEnvironmentVariable(name), out var v) ? v : fallback;
}

public sealed class PermanentFailure(string message) : Exception(message);

/// Stands in for yt-dlp, Whisper and the vault.
public sealed class FakeWork(Settings settings, Db db, ILogger<FakeWork> log) : IFakeWork
{
    public Task Download(Video v, CancellationToken ct) => Wait(v, v.DownloadSeconds, ct);

    public async Task Transcribe(Video v, CancellationToken ct)
    {
        if (v.Permanent) throw new PermanentFailure("video is private");
        var attempt = db.Jobs.Local.Single().Attempts;
        if (attempt <= v.FailFirst) throw new InvalidOperationException($"fake failure on attempt {attempt}");
        await Wait(v, v.TranscribeSeconds, ct);
    }

    private async Task Wait(Video v, int seconds, CancellationToken ct)
    {
        // Blocking: holds its thread and ignores cancellation, like a native call.
        if (v.Blocking) Thread.Sleep(TimeSpan.FromSeconds(seconds));
        else await Task.Delay(TimeSpan.FromSeconds(seconds), ct);
    }

    public Task CreateNote(Video v) => Write(v, $"# {v.ProviderId}\n");

    public async Task AddTranscript(Video v)
    {
        var path = PathOf(v);
        var text = await File.ReadAllTextAsync(path);
        if (!text.Contains("## Transcript")) await Write(v, text + "## Transcript\nfake words\n");
        else log.LogInformation("note already has the transcript");
        if (settings.CrashAt == "after-note")
        {
            log.LogWarning("CRASH after the note write, before the database save");
            System.Diagnostics.Process.GetCurrentProcess().Kill();
            await Task.Delay(Timeout.Infinite);
        }
    }

    private string PathOf(Video v) => Path.Combine(settings.Notes, v.ProviderId + ".md");

    private async Task Write(Video v, string text)
    {
        Directory.CreateDirectory(settings.Notes);
        var temp = PathOf(v) + ".tmp";
        await File.WriteAllTextAsync(temp, text);
        File.Move(temp, PathOf(v), overwrite: true);
    }
}
