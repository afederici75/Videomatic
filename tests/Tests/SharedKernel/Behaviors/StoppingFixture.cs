using System.Diagnostics;
using Ardalis.Result;
using Videomatic.SharedKernel.Behaviors.Logging;
using Videomatic.SharedKernel.Behaviors.Tracing;

namespace Videomatic.Tests.SharedKernel.Behaviors;

/// <summary>What is recorded of a command that is running when the app is asked to stop.</summary>
public sealed class StoppingFixture
{
    private readonly RecordedLogs _logs = new();

    [Fact]
    public async Task A_cancelled_command_is_logged_as_finished_not_as_a_crash()
    {
        await Assert.ThrowsAsync<OperationCanceledException>(() => Log(new OperationCanceledException()));

        Assert.Collection(
            _logs.Entries,
            started => Assert.Contains("Started", started.Message),
            finished =>
            {
                Assert.Equal(LogLevel.Information, finished.Level);
                Assert.Equal("Cancelled StoppedCommand after 0 ms", finished.Message);
            });
    }

    [Fact]
    public async Task A_failure_while_stopping_is_still_logged_as_an_error()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => Log(new InvalidOperationException("broken")));

        var error = Assert.Single(_logs.Entries, entry => entry.Level == LogLevel.Error);
        Assert.Contains("broken", error.Error);
    }

    [Theory]
    [InlineData(true, ActivityStatusCode.Unset)]
    [InlineData(false, ActivityStatusCode.Error)]
    public async Task Only_a_failure_marks_the_span_while_stopping(bool cancellation, ActivityStatusCode expected)
    {
        using var source = new ActivitySource($"{nameof(StoppingFixture)}{cancellation}");
        var spans = new List<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = candidate => candidate == source,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = spans.Add,
        };
        ActivitySource.AddActivityListener(listener);
        var behavior = new TracingBehavior<StoppedCommand, Result>(new TracingBehaviorOptions(source));
        Exception failure = cancellation ? new OperationCanceledException() : new InvalidOperationException();

        await Assert.ThrowsAnyAsync<Exception>(() => behavior.Handle(
            new StoppedCommand(), _ => throw failure, new CancellationToken(canceled: true)));

        Assert.Equal(expected, Assert.Single(spans).Status);
    }

    [Fact]
    public async Task A_refusal_that_gives_no_reason_says_so()
    {
        await Behavior().Handle(
            new StoppedCommand(), _ => Task.FromResult(Result.NotFound()), TestContext.Current.CancellationToken);

        Assert.Equal(
            "Finished StoppedCommand with NotFound in 0 ms: No reason was given.", _logs.Entries.Last().Message);
    }

    private Task<Result> Log(Exception failure) =>
        Behavior().Handle(new StoppedCommand(), _ => throw failure, new CancellationToken(canceled: true));

    private LoggingBehavior<StoppedCommand, Result> Behavior()
    {
        // Left undisposed, as what it logs to is the test's to keep.
        var factory = LoggerFactory.Create(logging => logging
            .SetMinimumLevel(LogLevel.Trace)
            .AddProvider(_logs));
        return new LoggingBehavior<StoppedCommand, Result>(
            new NobodyInParticular(),
            new StoppedClock(),
            factory.CreateLogger<LoggingBehavior<StoppedCommand, Result>>());
    }
}
