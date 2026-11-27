using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace Videomatic.Domain.Videos;

/// <summary>Reads the YouTube addresses a person pastes, so that no client has to.</summary>
public static partial class YouTubeAddress
{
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

    /// <summary>Reads the Video an address stands for.</summary>
    /// <returns>Whether it is the address of a YouTube video.</returns>
    public static bool TryParse(string? address, [NotNullWhen(true)] out ProviderVideoId? providerVideoId)
    {
        providerVideoId = null;
        var text = address?.Trim() ?? string.Empty;
        if (!HasScheme(text))
        {
            text = AssumedScheme + text;
        }

        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            return false;
        }

        var path = uri.AbsolutePath.Split(PathSeparator, StringSplitOptions.RemoveEmptyEntries);
        var id = (uri.Host, path) switch
        {
            (ShortHost, [var only]) => only,
            (var host, [WatchPath]) when LongHosts.Contains(host) => WatchedId(uri.Query),
            (var host, [var kind, var second]) when LongHosts.Contains(host) && IdPaths.Contains(kind) => second,
            _ => string.Empty,
        };

        if (!IsId(id))
        {
            return false;
        }

        providerVideoId = new ProviderVideoId(Provider.YouTube, id);
        return true;
    }

    /// <summary>Reads what a person may name a Video by: its YouTube ID, or any address of it.</summary>
    public static bool TryParseAddressOrId(string? text, [NotNullWhen(true)] out ProviderVideoId? providerVideoId)
    {
        if (text is not null && IsId(text))
        {
            providerVideoId = new ProviderVideoId(Provider.YouTube, text);
            return true;
        }

        return TryParse(text, out providerVideoId);
    }

    /// <summary>The address kept for a YouTube Video.</summary>
    public static string For(ProviderVideoId id) => WatchAddress + id.Value;

    // A "://" further along belongs to a link carried in the query.
    private static bool HasScheme(string text)
    {
        var delimiter = text.IndexOf(Uri.SchemeDelimiter, StringComparison.Ordinal);
        return delimiter >= 0 && delimiter < text.IndexOfAny(AfterHost);
    }

    private static bool IsId(string text) => IdShape().IsMatch(text) && !NotIds.Contains(text);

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
