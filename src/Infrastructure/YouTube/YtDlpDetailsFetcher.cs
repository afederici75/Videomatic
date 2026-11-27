using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Videomatic.Infrastructure.YouTube;

/// <summary>Asks YouTube about a video with the <c>yt-dlp</c> program.</summary>
internal sealed class YtDlpDetailsFetcher(YtDlpSettings settings, TimeProvider timeProvider) : IVideoDetailsFetcher
{
    private const string UploadDateFormat = "yyyyMMdd";
    private const string TitleField = "title";
    private const string ChannelField = "channel";
    private const string UploaderField = "uploader";
    private const string UploadDateField = "upload_date";
    private const string DurationField = "duration";
    private const string LiveStatusField = "live_status";

    // How long the app is given to hear that it is stopping, after the program was interrupted.
    private static readonly TimeSpan StopNotice = TimeSpan.FromSeconds(2);

    // Without cookies or a PO token plugin; yt-dlp finds no JavaScript runtime unless one is named.
    private static readonly string[] Options =
        ["--ignore-config", "--js-runtimes", "node", "--no-warnings", "--no-playlist", "--dump-single-json", "--"];

    private readonly YtDlpSettings _settings = settings ?? throw new ArgumentNullException(nameof(settings));
    private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

    public async Task<Result<VideoDetails>> Fetch(
        ProviderVideoId providerVideoId, string address, CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo(_settings.Path)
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

        foreach (var argument in Options.Append(address))
        {
            start.ArgumentList.Add(argument);
        }

        Process process;
        try
        {
            process = Process.Start(start)!;
        }
        catch (Win32Exception exception)
        {
            return Result.Error($"yt-dlp could not be started: {exception.Message}");
        }

        using (process)
        {
            var (output, error) = await Finish(process, cancellationToken);
            if (process.ExitCode == 0)
            {
                return Read(output);
            }

            // Ctrl+C in the app's terminal reaches the program as well, which may end before the app
            // knows it is stopping. A shutdown is no failure of the video's.
            if (YtDlpRefusals.WasInterrupted(error, process.ExitCode))
            {
                await Task.Delay(StopNotice, _timeProvider, cancellationToken);
            }

            return YtDlpRefusals.Read(error, process.ExitCode);
        }
    }

    private static async Task<(string Output, string Error)> Finish(
        Process process, CancellationToken cancellationToken)
    {
        try
        {
            var output = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var error = process.StandardError.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);
            return (await output, await error);
        }
        catch (OperationCanceledException)
        {
            // With whatever it started, and gone before this returns.
            process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync(CancellationToken.None);
            throw;
        }
    }

    private static Result<VideoDetails> Read(string output)
    {
        try
        {
            using var document = JsonDocument.Parse(output);
            var video = document.RootElement;
            if (YtDlpRefusals.LiveRefusal(Text(video, LiveStatusField)) is { } live)
            {
                return Result.Invalid(new ValidationError(live));
            }

            return new VideoDetails(
                Text(video, TitleField) ?? string.Empty,
                Text(video, ChannelField) ?? Text(video, UploaderField),
                DateOnly.TryParseExact(
                    Text(video, UploadDateField), UploadDateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None,
                    out var uploaded)
                    ? uploaded
                    : null,
                video.TryGetProperty(DurationField, out var duration) && duration.ValueKind == JsonValueKind.Number
                    ? TimeSpan.FromSeconds(Math.Round(duration.GetDouble()))
                    : null);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            return Result.Error("yt-dlp answered with something that is not a video's details.");
        }
    }

    private static string? Text(JsonElement video, string name) =>
        video.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
