using Microsoft.Extensions.Logging;

namespace Videomatic.Tests.Support;

public sealed record RecordedLog(
    string Category,
    LogLevel Level,
    string Message,
    string? Error,
    IReadOnlyList<KeyValuePair<string, object?>> Values)
{
    /// <summary>Everything the entry would show anyone, as one text.</summary>
    public string Text => string.Join(
        '\n', Values.Select(value => $"{value.Key}={value.Value}").Prepend(Message).Append(Error));
}
