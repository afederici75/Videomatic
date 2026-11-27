namespace Videomatic.SharedKernel.Behaviors;

internal static class TelemetryIdsExtensions
{
    // Some IDs, such as a new Video's, are known only from what the handler returns.
    public static IReadOnlyList<KeyValuePair<string, object>> Ids<TResponse>(this TResponse response) =>
        response is Ardalis.Result.IResult result && result.IsSuccessful() && result.GetValue() is ITelemetryIds found
            ? [.. found.TelemetryIds]
            : [];
}
