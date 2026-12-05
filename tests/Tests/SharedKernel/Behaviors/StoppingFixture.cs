using System.Diagnostics;
using Ardalis.Result;
using Videomatic.SharedKernel.Behaviors.Tracing;

namespace Videomatic.Tests.SharedKernel.Behaviors;

/// <summary>What is recorded of a command that is running when the app is asked to stop.</summary>
public sealed class StoppingFixture
{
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
        var behavior = new TracingBehavior<StoppedCommand, Result>(
            new TracingBehaviorOptions(source), new NobodyInParticular());
        Exception failure = cancellation ? new OperationCanceledException() : new InvalidOperationException();

        await Assert.ThrowsAnyAsync<Exception>(() => behavior.Handle(
            new StoppedCommand(), _ => throw failure, new CancellationToken(canceled: true)));

        Assert.Equal(expected, Assert.Single(spans).Status);
    }
}
