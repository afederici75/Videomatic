namespace Videomatic.SharedKernel;

public static class ActivityExtensions
{
    /// <summary>Puts each value on the span as a tag of its own.</summary>
    internal static void SetTags(this Activity? span, IEnumerable<KeyValuePair<string, object>> tags)
    {
        foreach (var (name, value) in tags)
        {
            span?.SetTag(name, value);
        }
    }

    /// <summary>Marks a span as failed and records why.</summary>
    public static void MarkFailed(this Activity? span, Exception exception)
    {
        span?.SetStatus(ActivityStatusCode.Error);
        span?.AddException(exception);
    }
}
