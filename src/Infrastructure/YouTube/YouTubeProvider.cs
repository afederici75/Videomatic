using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Ardalis.Result;
using Microsoft.Extensions.Options;

namespace Videomatic.Infrastructure.YouTube;

/// <summary>
/// YouTube, reached through the <c>yt-dlp</c> program, which it asks about a video. A video that is live, or not yet started, is
/// answered with an invalid result. A failure of the program is forbidden if YouTube will never give the
/// video, such as a private or removed one; unavailable if Ctrl+C stopped it; and otherwise an error. Each
/// says what the program said.
/// </summary>
internal sealed partial class YouTubeProvider(IOptions<YtDlpOptions> options) : IVideoProvider
{
    private readonly IOptions<YtDlpOptions> _options = options ?? throw new ArgumentNullException(nameof(options));

    public async Task<Result<VideoDetails>> FetchDetailsAsync(
        ProviderVideoId providerVideoId, CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo(_options.Value.Path)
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

        foreach (var argument in Arguments.Append(providerVideoId.ToAddress()))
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
            var (output, error) = await FinishAsync(process, cancellationToken);
            if (process.ExitCode == 0)
            {
                return Read(output);
            }

            var reason = Reason(error, process.ExitCode);
            if (WasInterrupted(reason, process.ExitCode))
            {
                return Result.Unavailable(reason);
            }

            return IsLasting(reason) ? Result.Forbidden(reason) : Result.Error(reason);
        }
    }

    private const string UploadDateFormat = "yyyyMMdd";
    private const string TitleField = "title";
    private const string ChannelField = "channel";
    private const string UploadDateField = "upload_date";
    private const string DurationField = "duration";
    private const string LiveStatusField = "live_status";
    private const string LiveStatus = "is_live";
    private const string ScheduledStatus = "is_upcoming";
    private const string ProcessingStatus = "post_live";
    private const string ErrorPrefix = "ERROR:";
    private const string NoDetails = "yt-dlp answered with something that is not a video's details.";

    // No settings of the person's own, so no cookies. It finds no JavaScript runtime unless one is named.
    // What follows "--" is never read as an option, whatever it starts with.
    private static readonly IReadOnlyList<string> Arguments =
        ["--ignore-config", "--js-runtimes", "node", "--no-warnings", "--no-playlist", "--dump-single-json", "--"];

    private static async Task<(string Output, string Error)> FinishAsync(
        Process process, CancellationToken cancellationToken)
    {
        try
        {
            // Both at once, as a program waits for whichever nobody reads.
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
            if (NotFinished(Text(video, LiveStatusField)) is { } refusal)
            {
                return Result.Invalid(new ValidationError(refusal));
            }

            return Text(video, TitleField) is { } title && !string.IsNullOrWhiteSpace(title)
                ? new VideoDetails(
                    title,
                    Text(video, ChannelField),
                    Uploaded(video),
                    Duration(video))
                : Result.Error(NoDetails);
        }
        // What is not JSON, and JSON that is not an object.
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            return Result.Error(NoDetails);
        }
    }

    // Why a video cannot be imported, or null. Said by the video's own live status, not by any message.
    private static string? NotFinished(string? liveStatus) => liveStatus switch
    {
        LiveStatus => "Cannot add a live video.",
        ScheduledStatus => "Cannot add a video that has not started yet.",
        ProcessingStatus => "Cannot add a live stream that is still being processed.",
        _ => null,
    };

    private static string? Text(JsonElement video, string name) =>
        video.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static DateOnly? Uploaded(JsonElement video) => DateOnly.TryParseExact(
        Text(video, UploadDateField), UploadDateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None,
        out var uploaded)
        ? uploaded
        : null;

    // To the nearest second.
    private static TimeSpan? Duration(JsonElement video) =>
        video.TryGetProperty(DurationField, out var duration) && duration.ValueKind == JsonValueKind.Number
            ? TimeSpan.FromSeconds(Math.Round(duration.GetDouble()))
            : null;

    // What yt-dlp says when Ctrl+C reaches it, and the exit code of a program the signal stopped outright.
    private const string InterruptedByUser = "Interrupted by user";
    private const int StoppedByCtrlC = 130;

    private static bool WasInterrupted(string reason, int exitCode) =>
        exitCode == StoppedByCtrlC || reason.Contains(InterruptedByUser, StringComparison.Ordinal);

    // What YouTube says of a video it will never give, as yt-dlp passes it on. Anything else may pass, such
    // as a bot check or a lost connection.
    private static readonly IReadOnlyList<string> LastingRefusals =
    [
        "Private video",
        "Video unavailable",
        "This video has been removed",
        "account associated with this video has been terminated",
        "Sign in to confirm your age",
        "members-only content",
        "available to this channel's members",
        "requires payment to watch",
        "not made this video available in your country",
        "This live event will begin",
        "Premieres in",
    ];

    // Said by YouTube when it is asked too often, alongside words that would otherwise mean a lasting refusal.
    private const string PassingRefusal = "try again later";

    private static bool IsLasting(string reason) =>
        !reason.Contains(PassingRefusal, StringComparison.OrdinalIgnoreCase)
        && LastingRefusals.Any(refusal => reason.Contains(refusal, StringComparison.OrdinalIgnoreCase));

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

    // What stands before the message: the word, the part of yt-dlp that spoke, and the video's ID.
    [GeneratedRegex($@"\A{ErrorPrefix}\s*(\[[^\]]*\]\s*([A-Za-z0-9_-]+:\s*)?)?")]
    private static partial Regex ErrorLabel();
}
