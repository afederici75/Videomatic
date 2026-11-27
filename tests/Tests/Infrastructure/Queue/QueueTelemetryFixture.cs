using System.Collections.Concurrent;
using System.Diagnostics.Metrics;
using Videomatic.Domain.Videos;
using Videomatic.Domain.Jobs;
using Videomatic.SharedKernel.CQRS;
using Microsoft.Extensions.DependencyInjection;

namespace Videomatic.Tests.Infrastructure.Queue;

[Collection(AloneCollection.Name)]
public sealed class QueueTelemetryFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    private const string Id = "BaOAjmj1Sdk";

    [Fact]
    public async Task An_import_is_one_trace_from_the_request_to_the_note()
    {
        // So that the trace holds only this Import.
        await Wait.AWhile();
        Traces.Clear();

        var video = await Library.Submit(Id);
        await Library.WaitForNote(video);
        await Wait.Until(
            () => Traces.Spans.Any(span => span.OperationName == "Job FetchDetailsCommand"), "the Job's span");

        var request = Assert.Single(Traces.Spans, span => span.ParentId is null);
        Assert.All(Traces.Spans, span => Assert.Equal(request.TraceId, span.TraceId));
        var delivery = Assert.Single(Traces.Spans, span => span.OperationName == "Deliver VideoSubmittedEvent");
        var handler = Assert.Single(Traces.Spans, span => span.OperationName == "QueueDetailsJobHandler");
        var job = Assert.Single(Traces.Spans, span => span.OperationName == "Job FetchDetailsCommand");
        var command = Assert.Single(Traces.Spans, span => span.OperationName == "FetchDetailsCommand");
        Assert.Equal(delivery.SpanId, handler.ParentSpanId);
        Assert.Equal(handler.SpanId, job.ParentSpanId);
        Assert.Equal(job.SpanId, command.ParentSpanId);
        Assert.Equal(1, job.GetTagItem("attempt"));
        Assert.Equal(video.Id.Value, job.GetTagItem("VideoId"));
        Assert.Equal(video.Id.Value, handler.GetTagItem("VideoId"));
    }

    [Fact]
    public async Task Submitting_a_video_again_starts_a_new_trace()
    {
        YouTube.RefusesNext("Private video.");
        var video = await Library.Submit(Id);
        await Library.WaitForFailed(video);
        await Wait.AWhile();
        Traces.Clear();

        await Library.Submit(Id);
        await Library.WaitForNote(video);
        await Wait.Until(
            () => Traces.Spans.Any(span => span.OperationName == "Job FetchDetailsCommand"), "the Job's span");

        var request = Assert.Single(Traces.Spans, span => span.ParentId is null);
        Assert.All(Traces.Spans, span => Assert.Equal(request.TraceId, span.TraceId));
    }

    [Fact]
    public async Task Looking_for_work_leaves_no_trace()
    {
        await Wait.AWhile();
        Traces.Clear();

        await Wait.AWhile();
        await Library.List();

        Assert.Empty(Traces.Spans);
    }

    [Fact]
    public async Task An_event_handler_is_logged_by_name_with_the_videos_id()
    {
        var video = await Library.Submit(Id);
        await Library.WaitForNote(video);

        var started = Assert.Single(
            Logs.Entries,
            entry => entry.Message == "Started QueueDetailsJobHandler" && entry.Level == LogLevel.Information);
        Assert.Contains(new KeyValuePair<string, object?>("VideoId", video.Id.Value), started.Values);
    }

    [Fact]
    public async Task How_long_a_job_waited_is_measured()
    {
        var waits = new ConcurrentQueue<double>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, meters) =>
        {
            if (instrument.Meter.Name == "Videomatic" && instrument.Name == "videomatic.job.wait")
            {
                meters.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<double>((_, value, _, _) => waits.Enqueue(value));
        listener.Start();

        await Library.WaitForNote(await Library.Submit(Id));

        Assert.InRange(Assert.Single(waits), 0, 10);
    }

    [Fact]
    public async Task Background_work_says_who_it_is()
    {
        await Library.WaitForNote(await Library.Submit(Id));

        await using var scope = App.Services.CreateAsyncScope();
        var video = Assert.Single(
            await scope.ServiceProvider.GetRequiredService<IReadRepository<Video>>().ListAsync(Cancellation));
        var job = Assert.Single(
            await scope.ServiceProvider.GetRequiredService<IReadRepository<Job>>().ListAsync(Cancellation));
        Assert.Equal(("owner", "worker"), (video.CreatedBy, video.UpdatedBy));
        Assert.Equal(("outbox", "worker"), (job.CreatedBy, job.UpdatedBy));
    }
}
