namespace Videomatic.SharedKernel;

public static class ActivityExtensions
{
    /// <summary>Marks a span as failed and records why.</summary>
    public static void MarkFailed(this Activity? span, Exception exception)
    {
        span?.SetStatus(ActivityStatusCode.Error);
        span?.AddException(exception);
    }
}
