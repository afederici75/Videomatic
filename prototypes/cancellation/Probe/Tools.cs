// PROTOTYPE - throwaway.
using System.Diagnostics;

static class Log
{
    public static void Line(string message) => Console.WriteLine($"{DateTime.UtcNow:HH:mm:ss.fff} {message}");
}

static class External
{
    /// Runs a program; cancelling kills it and its children, then waits until it is gone.
    public static async Task<(int Code, string Output, string Errors)> Run(string program, IReadOnlyList<string> arguments, CancellationToken ct)
    {
        var start = new ProcessStartInfo(program) { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var a in arguments) start.ArgumentList.Add(a);
        // TIE=1: ask the system to kill the child if this process dies.
        if (Environment.GetEnvironmentVariable("TIE") == "1") start.KillOnParentExit = true;
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync(CancellationToken.None);
        var errors = process.StandardError.ReadToEndAsync(CancellationToken.None);
        try { await process.WaitForExitAsync(ct); }
        catch (OperationCanceledException)
        {
            var kill = Stopwatch.StartNew();
            process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync(CancellationToken.None);
            var exited = kill.ElapsedMilliseconds;
            await Task.WhenAny(Task.WhenAll(output, errors), Task.Delay(5000));
            Log.Line($"killed {program}: exit {process.ExitCode} after {exited} ms, pipes closed={output.IsCompleted && errors.IsCompleted} after {kill.ElapsedMilliseconds} ms");
            throw;
        }
        return (process.ExitCode, await output, await errors);
    }

    /// Processes other than this one that look like our tools, with their state (Z = zombie).
    public static string Others()
    {
        var found = new List<string>();
        foreach (var dir in Directory.EnumerateDirectories("/proc"))
        {
            if (!int.TryParse(Path.GetFileName(dir), out var pid) || pid == Environment.ProcessId) continue;
            try
            {
                var stat = File.ReadAllText(dir + "/stat");
                var name = stat[(stat.IndexOf('(') + 1)..stat.LastIndexOf(')')];
                var state = stat[stat.LastIndexOf(')') + 2];
                var line = File.ReadAllText(dir + "/cmdline").Replace('\0', ' ');
                if (name is "ffmpeg" or "node" || name.StartsWith("yt-dlp") || (name.StartsWith("python") && line.Contains("yt-dlp")))
                    found.Add($"{pid}:{name}:{state}");
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        return found.Count == 0 ? "none" : string.Join(' ', found);
    }

    public static string Files(string folder) => !Directory.Exists(folder) ? "no folder" :
        string.Join(", ", new DirectoryInfo(folder).GetFiles().OrderBy(f => f.Name).Select(f => $"{f.Name} {f.Length:N0}")) is { Length: > 0 } s ? s : "empty";
}

static class Work
{
    public static async Task Decode(string audio, string wave, CancellationToken ct)
    {
        var run = await External.Run("ffmpeg", ["-y", "-loglevel", "error", "-i", audio, "-ar", "16000", "-ac", "1", "-c:a", "pcm_s16le", wave], ct);
        if (run.Code != 0) throw new InvalidOperationException(run.Errors);
    }

    public static async Task<string> Download(string url, string folder, string rate, CancellationToken ct)
    {
        Directory.CreateDirectory(folder);
        List<string> a = ["--ignore-config", "--js-runtimes", "node", "--no-cache-dir", "--no-playlist", "--no-progress",
            "-f", "bestaudio[abr<=96]/bestaudio/best", "-o", Path.Combine(folder, "audio.%(ext)s"), "--print", "after_move:filepath"];
        if (rate != "0") a.AddRange(["--limit-rate", rate]);
        a.Add(url);
        var run = await External.Run("yt-dlp", a, ct);
        if (run.Code != 0) throw new InvalidOperationException(run.Errors.Trim());
        return run.Output.Trim().Split('\n')[^1];
    }

    public static async Task<double> Seconds(string file)
    {
        var run = await External.Run("ffprobe", ["-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", file], default);
        return double.TryParse(run.Output.Trim(), System.Globalization.CultureInfo.InvariantCulture, out var s) ? s : -1;
    }
}
