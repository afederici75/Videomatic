using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace Videomatic.Domain.Videos.ValueObjects;

/// <summary>
/// What makes two submissions the same Video: the Provider and the Provider's own ID. It is never the
/// key, which the database assigns. It reads what a person pastes, so that no client has to.
/// </summary>
public sealed partial record ProviderVideoId(Provider Provider, string Value) : IExternalId
{
    private const char Separator = ':';
    private const string ShortHost = "youtu.be";
    private const string WatchPath = "watch";
    private const string WatchIdPrefix = "v=";
    private const string WatchAddress = "https://www.youtube.com/watch?v=";
    private const string AssumedScheme = "https://";
    private const char PathSeparator = '/';
    private const char QuerySeparator = '&';

    private static readonly char[] AfterHost = ['/', '?', '#'];

    // Embedded players for a playlist or a channel, whose names happen to look like IDs.
    private static readonly HashSet<string> NotIds = ["videoseries", "live_stream"];

    private static readonly HashSet<string> LongHosts =
    [
        "youtube.com",
        "www.youtube.com",
        "m.youtube.com",
        "music.youtube.com",
        "youtube-nocookie.com",
        "www.youtube-nocookie.com",
    ];

    // The first part of a path whose second part is the ID.
    private static readonly HashSet<string> IdPaths = ["shorts", "live", "embed", "v"];

    public string ProviderName => Provider.ToString().ToLowerInvariant();

    // Explicit, so that a saved event does not hold it too.
    string IExternalId.Issuer => Provider.ToString();

    /// <summary>Reads a YouTube ID, or any address of a YouTube video.</summary>
    /// <returns>Whether the text names a video.</returns>
    public static bool TryParse(string? text, [NotNullWhen(true)] out ProviderVideoId? providerVideoId)
    {
        var trimmed = text?.Trim() ?? string.Empty;
        var id = IsId(trimmed) ? trimmed : IdInAddress(trimmed);
        providerVideoId = IsId(id) ? new ProviderVideoId(Provider.YouTube, id) : null;
        return providerVideoId is not null;
    }

    /// <summary>As <see cref="TryParse"/>, for text already known to name a video.</summary>
    /// <exception cref="FormatException">It does not.</exception>
    public static ProviderVideoId Parse(string? text) => TryParse(text, out var providerVideoId)
        ? providerVideoId
        : throw new FormatException("The text names no video.");

    /// <summary>The video's one address, the same whichever way the video was named.</summary>
    public string ToAddress() => WatchAddress + Value;

    public override string ToString() => $"{ProviderName}{Separator}{Value}";

    private static bool IsId(string text) => IdShape().IsMatch(text) && !NotIds.Contains(text);

    // Empty when the text is not the address of a YouTube video.
    private static string IdInAddress(string text)
    {
        var address = HasScheme(text) ? text : AssumedScheme + text;
        if (!Uri.TryCreate(address, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            return string.Empty;
        }

        var path = uri.AbsolutePath.Split(PathSeparator, StringSplitOptions.RemoveEmptyEntries);
        return (uri.Host, path) switch
        {
            (ShortHost, [var only]) => only,
            (var host, [WatchPath]) when LongHosts.Contains(host) => WatchedId(uri.Query),
            (var host, [var kind, var second]) when LongHosts.Contains(host) && IdPaths.Contains(kind) => second,
            _ => string.Empty,
        };
    }

    // A "://" further along belongs to a link carried in the query.
    private static bool HasScheme(string text)
    {
        var delimiter = text.IndexOf(Uri.SchemeDelimiter, StringComparison.Ordinal);
        return delimiter >= 0 && delimiter < text.IndexOfAny(AfterHost);
    }

    // Empty when the query names no video.
    private static string WatchedId(string query)
    {
        var part = query
            .TrimStart('?')
            .Split(QuerySeparator)
            .FirstOrDefault(part => part.StartsWith(WatchIdPrefix, StringComparison.Ordinal), WatchIdPrefix);
        return part[WatchIdPrefix.Length..];
    }

    [GeneratedRegex(@"\A[A-Za-z0-9_-]{11}\z")]
    private static partial Regex IdShape();
}
