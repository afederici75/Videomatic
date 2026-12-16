using Ardalis.Result;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using Videomatic.Infrastructure.Media;

namespace Videomatic.Infrastructure.YouTube;

/// <summary>
/// Brings a video's audio from YouTube with the <c>yt-dlp</c> program, into a folder of its own for the attempt,
/// and moves the file into the audio folder only once it is whole. The attempt's folder is gone when this
/// returns, whatever happened. A failure of the program is invalid if YouTube will never give the video, such as
/// a private or removed one, and otherwise an error; either says what the program said.
/// </summary>
internal sealed partial class YtDlpAudioDownloader(IOptions<YtDlpOptions> yt, IOptions<MediaOptions> media)
    : IAudioDownloader
{
    private const string ErrorPrefix = "ERROR:";
    private const string ProgressPrefix = "download:";
    private const string AttemptFolderPrefix = ".attempt-";
    private const int Whole = 100;

    // Audio only, and the smallest that speech needs. The file is named after the video's ID.
    private const string Format = "bestaudio[abr<=96]/bestaudio/best";

    // No settings of the person's own, so no cookies. It finds no JavaScript runtime unless one is named.
    // What follows "--" is never read as an option, whatever it starts with.
    private static readonly IReadOnlyList<string> Arguments =
    [
        "--ignore-config", "--js-runtimes", "node", "--no-warnings", "--no-playlist", "--newline",
        "--progress-template", $"{ProgressPrefix}%(progress._percent_str)s",
        "-f", Format, "--no-simulate", "--print", "after_move:filepath",
    ];

    private readonly IOptions<YtDlpOptions> _yt = yt ?? throw new ArgumentNullException(nameof(yt));
    private readonly IOptions<MediaOptions> _media = media ?? throw new ArgumentNullException(nameof(media));

    public async Task<Result> DownloadAsync(
        ProviderVideoId providerVideoId, Func<int, Task> progress, CancellationToken cancellationToken)
    {
        var audioFolder = _media.Value.AudioPath;
        // Fresh for each attempt, so that nothing a failed one left can be taken for the audio.
        var attempt = Directory.CreateDirectory(
            Path.Combine(audioFolder, AttemptFolderPrefix + Guid.NewGuid().ToString("N")));
        try
        {
            var run = await RunAsync(providerVideoId, attempt.FullName, progress, cancellationToken);
            if (run.ExitCode != 0)
            {
                var reason = Reason(run.Error, run.ExitCode);
                return YtDlpRefusals.IsLasting(reason) ? Result.Invalid(new ValidationError(reason)) : Result.Error(reason);
            }

            var file = run.Printed.LastOrDefault(File.Exists);
            if (file is null)
            {
                return Result.Error("yt-dlp finished without saying where the audio is.");
            }

            File.Move(file, Path.Combine(audioFolder, Path.GetFileName(file)), overwrite: true);
            return Result.Success();
        }
        catch (Win32Exception exception)
        {
            return Result.Error($"yt-dlp could not be started: {exception.Message}");
        }
        finally
        {
            attempt.Delete(recursive: true);
        }
    }

    private async Task<Run> RunAsync(
        ProviderVideoId providerVideoId, string attemptFolder, Func<int, Task> progress,
        CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo(_yt.Value.Path)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        // So that it does not outlive an app that crashed.
        if (OperatingSystem.IsLinux() || OperatingSystem.IsWindows())
        {
            start.KillOnParentExit = true;
        }

        foreach (var argument in Arguments
            .Concat(["-o", Path.Combine(attemptFolder, "%(id)s.%(ext)s"), "--", providerVideoId.ToAddress()]))
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start)!;
        try
        {
            // Both at once, as a program waits for whichever nobody reads.
            var error = process.StandardError.ReadToEndAsync(cancellationToken);
            var printed = new List<string>();
            while (await process.StandardOutput.ReadLineAsync(cancellationToken) is { } line)
            {
                if (PercentOf(line) is { } percent)
                {
                    await progress(percent);
                }
                else if (line.Length > 0)
                {
                    printed.Add(line.Trim());
                }
            }

            await process.WaitForExitAsync(cancellationToken);
            return new Run(process.ExitCode, await error, printed);
        }
        catch (OperationCanceledException)
        {
            // With whatever it started, and gone before this returns.
            process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync(CancellationToken.None);
            throw;
        }
    }

    // Whole percent from a line such as "download:  42.3%", rounded down so that 100 means finished.
    private static int? PercentOf(string line)
    {
        if (!line.StartsWith(ProgressPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        var match = Percent().Match(line);
        return match.Success
            ? Math.Min(Whole, (int)double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture))
            : null;
    }

    // The program's own message, which may run over several lines, or else the last thing it said.
    private static string Reason(string error, int exitCode)
    {
        var lines = error.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var first = Array.FindIndex(lines, line => line.StartsWith(ErrorPrefix, StringComparison.Ordinal));
        if (first < 0)
        {
            return lines is [.., var last] ? last : $"yt-dlp stopped with exit code {exitCode}.";
        }

        return ErrorLabel().Replace(string.Join(' ', lines.Skip(first)), string.Empty);
    }

    private sealed record Run(int ExitCode, string Error, IReadOnlyList<string> Printed);

    [GeneratedRegex(@"(\d+(?:\.\d+)?)\s*%")]
    private static partial Regex Percent();

    // What stands before the message: the word, the part of yt-dlp that spoke, and the video's ID.
    [GeneratedRegex($@"\A{ErrorPrefix}\s*(\[[^\]]*\]\s*([A-Za-z0-9_-]+:\s*)?)?")]
    private static partial Regex ErrorLabel();
}
