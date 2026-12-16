namespace Videomatic.Infrastructure.YouTube;

/// <summary>Tells what <c>yt-dlp</c> says of a video YouTube will never give from what it says of one it may.</summary>
internal static class YtDlpRefusals
{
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

    public static bool IsLasting(string reason) =>
        !reason.Contains(PassingRefusal, StringComparison.OrdinalIgnoreCase)
        && LastingRefusals.Any(refusal => reason.Contains(refusal, StringComparison.OrdinalIgnoreCase));
}
