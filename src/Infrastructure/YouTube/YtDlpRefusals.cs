using System.Text.RegularExpressions;

namespace Videomatic.Infrastructure.YouTube;

/// <summary>
/// Tells the refusals that last from trouble that may pass. Only a refusal known to last ends an
/// Import at once; anything unrecognised is tried again.
/// </summary>
internal static partial class YtDlpRefusals
{
    private const string ErrorPrefix = "ERROR:";
    private const string InterruptedMessage = "Interrupted by user";

    // As a program ended by a signal reports it: 128 and the signal's number.
    private const int EndedByInterrupt = 130;
    private const int EndedByTermination = 143;

    // Looked for first, because YouTube words some of these like the lasting ones.
    private static readonly string[] Passing = ["not a bot", "try again later", "rate-limited", "captcha"];

    // YouTube's wording, as yt-dlp passes it on.
    private static readonly string[] Lasting =
    [
        "private video",
        "this video is private",
        "has been removed",
        "video unavailable",
        "this video is unavailable",
        "no longer available",
        "has been terminated",
        "confirm your age",
        "inappropriate for some users",
        "only available for registered users",
        "members-only",
        "channel's members",
        "join this channel",
        "requires payment",
        "premium members",
        "available in your country",
        "blocked it in your country",
        "from your location",
        "live stream recording is not available",
        "this live event will begin",
        "premieres in",
        "premiere will begin",
    ];

    /// <summary>Why a video cannot be imported yet because of what it is, or nothing.</summary>
    public static string? LiveRefusal(string? liveStatus) => liveStatus switch
    {
        "is_live" => "The video is live.",
        "is_upcoming" => "The video is scheduled and has not started.",
        "post_live" => "The live stream has just ended and is still being processed.",
        _ => null,
    };

    /// <summary>Whether the program was told to stop, rather than failing by itself.</summary>
    public static bool WasInterrupted(string error, int exitCode) =>
        exitCode is EndedByInterrupt or EndedByTermination
        || error.Contains(InterruptedMessage, StringComparison.Ordinal);

    /// <summary>What a failed run of the program amounts to.</summary>
    /// <param name="error">What it wrote to its error stream.</param>
    public static Result<VideoDetails> Read(string error, int exitCode)
    {
        var lines = error.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var first = Array.FindIndex(lines, line => line.StartsWith(ErrorPrefix, StringComparison.Ordinal));
        if (first < 0)
        {
            return Result.Error(lines is [.., var last] ? last : $"yt-dlp stopped with exit code {exitCode}.");
        }

        var reason = Source().Replace(lines[first], string.Empty);
        // A message may run over several lines.
        var whole = string.Join(' ', lines.Skip(first));
        return !Mentions(whole, Passing) && Mentions(whole, Lasting)
            ? Result.Invalid(new ValidationError(reason))
            : Result.Error(reason);
    }

    private static bool Mentions(string message, string[] phrases) =>
        phrases.Any(phrase => message.Contains(phrase, StringComparison.OrdinalIgnoreCase));

    // What stands before the message: the word, the part of yt-dlp that spoke, and the video's ID.
    [GeneratedRegex(@"\AERROR:\s*(\[[^\]]*\]\s*([A-Za-z0-9_-]+:\s*)?)?")]
    private static partial Regex Source();
}
