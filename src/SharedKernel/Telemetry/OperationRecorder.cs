using System.Diagnostics;
using System.Diagnostics.Metrics;
using Ardalis.Result;
using Microsoft.Extensions.Logging;

namespace Videomatic.SharedKernel.Telemetry;

/// <summary>
/// Writes the logs, trace steps and metrics of every operation in one place, so that handlers
/// contain no telemetry code.
/// </summary>
public sealed partial class OperationRecorder(ILogger<OperationRecorder> logger)
{
    /// <summary>The name the trace steps and metrics are published under.</summary>
    public const string SourceName = "Videomatic";

    private const string DurationMetric = "videomatic.operation.duration";
    private const string OperationTag = "operation";
    private const string OutcomeTag = "outcome";
    private const string CrashedOutcome = "Crashed";
    private const string CancelledOutcome = "Cancelled";

    private static readonly ActivitySource Traces = new(SourceName);
    private static readonly Meter Metrics = new(SourceName);

    // A histogram gives both how often an operation ran and how long it took.
    private static readonly Histogram<double> Duration = Metrics.CreateHistogram<double>(DurationMetric, unit: "s");

    private readonly ILogger<OperationRecorder> _logger = logger;

    public async ValueTask<TResponse> Record<TResponse>(
        string operation,
        object message,
        Func<CancellationToken, ValueTask<TResponse>> run,
        CancellationToken cancellationToken)
    {
        using var activity = Traces.StartActivity(operation);
        using var messageIds = Identify(activity, message);
        var started = Stopwatch.GetTimestamp();
        LogStarted(_logger, operation);

        TResponse response;
        try
        {
            response = await run(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Stopping on request, as at shutdown, is not an error.
            var elapsed = Measure(operation, CancelledOutcome, started);
            LogFinished(_logger, LogLevel.Information, operation, CancelledOutcome, elapsed.TotalMilliseconds);
            throw;
        }
        catch (Exception exception)
        {
            var elapsed = Measure(operation, CrashedOutcome, started);
            activity?.SetStatus(ActivityStatusCode.Error);
            activity?.AddException(exception);
            LogCrashed(_logger, exception, operation, elapsed.TotalMilliseconds);
            throw;
        }

        var result = response as IResult;
        var status = result?.Status ?? ResultStatus.Ok;
        var succeeded = status is ResultStatus.Ok or ResultStatus.Created or ResultStatus.NoContent;
        var outcome = status.ToString();

        // Some IDs, such as a new Video's, are known only once the operation has run.
        using var resultIds = Identify(activity, succeeded ? result?.GetValue() : null);
        activity?.SetTag(OutcomeTag, outcome);
        var duration = Measure(operation, outcome, started);
        LogFinished(
            _logger,
            succeeded ? LogLevel.Information : LogLevel.Warning,
            operation,
            outcome,
            duration.TotalMilliseconds);
        return response;
    }

    private static TimeSpan Measure(string operation, string outcome, long started)
    {
        var elapsed = Stopwatch.GetElapsedTime(started);
        Duration.Record(
            elapsed.TotalSeconds,
            new KeyValuePair<string, object?>(OperationTag, operation),
            new KeyValuePair<string, object?>(OutcomeTag, outcome));
        return elapsed;
    }

    // Puts the IDs on the trace step and on every log written while the returned scope is open.
    private IDisposable? Identify(Activity? activity, object? source)
    {
        if (source is not ITelemetryIds identified)
        {
            return null;
        }

        var ids = identified.TelemetryIds.ToList();
        foreach (var (name, value) in ids)
        {
            activity?.SetTag(name, value);
        }

        return _logger.BeginScope(ids);
    }

    [LoggerMessage(LogLevel.Information, "Started {Operation}")]
    private static partial void LogStarted(ILogger logger, string operation);

    [LoggerMessage("Finished {Operation} with {Outcome} in {DurationMilliseconds:0} ms")]
    private static partial void LogFinished(
        ILogger logger, LogLevel level, string operation, string outcome, double durationMilliseconds);

    [LoggerMessage(LogLevel.Error, "Crashed in {Operation} after {DurationMilliseconds:0} ms")]
    private static partial void LogCrashed(
        ILogger logger, Exception exception, string operation, double durationMilliseconds);
}
