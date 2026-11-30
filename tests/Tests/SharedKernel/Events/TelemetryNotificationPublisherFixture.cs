using System.Diagnostics;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Videomatic.Application;
using Videomatic.Domain.Videos;
using Videomatic.Domain.Videos.Enumerations;
using Videomatic.Domain.Videos.Events;
using Videomatic.Domain.Videos.ValueObjects;

namespace Videomatic.Tests.SharedKernel.Events;

/// <summary>What is recorded of each event handler, and of publishing an event.</summary>
[Collection(AloneCollection.Name)]
public sealed class TelemetryNotificationPublisherFixture(PostgresContainer postgres) : OutboxTest(postgres)
{
    private readonly StoppedClock _clock = new();

    [Fact]
    public async Task Each_handler_has_a_span_naming_it_and_the_video()
    {
        var id = await AddAsync(NewVideo());

        await WaitForEventsAsync(saved => saved is [{ Status: "Succeeded" }]);

        var span = Assert.Single(HandlerSpans("LogVideoCreatedHandler"));
        Assert.Equal(id.Value, span.GetTagItem("VideoId"));
        Assert.Equal("BaOAjmj1Sdk", span.GetTagItem("YouTube"));
        Assert.Equal(ActivityStatusCode.Unset, span.Status);
    }

    [Fact]
    public async Task Each_handler_is_logged_when_it_starts_and_when_it_finishes()
    {
        var id = await AddAsync(NewVideo());

        await WaitForEventsAsync(saved => saved is [{ Status: "Succeeded" }]);

        var entries = Logs.Entries
            .Where(entry => entry.Category.EndsWith(".TelemetryNotificationPublisher", StringComparison.Ordinal))
            .ToList();
        Assert.Collection(
            entries,
            started => Assert.StartsWith("Started LogVideoCreatedHandler (", started.Message),
            finished => Assert.StartsWith("Finished LogVideoCreatedHandler in ", finished.Message));
        Assert.All(entries, entry =>
        {
            Assert.Contains(new KeyValuePair<string, object?>("VideoId", id.Value), entry.Values);
            Assert.Contains(new KeyValuePair<string, object?>("YouTube", "BaOAjmj1Sdk"), entry.Values);
            Assert.Contains(new KeyValuePair<string, object?>("EventName", "VideoCreatedEvent"), entry.Values);
        });
    }

    [Fact]
    public async Task A_failing_handlers_span_records_why()
    {
        var id = await AddAsync(NewVideo());

        await ChangeAsync(id, video => video.Deleting(_clock));
        await WaitForEventsAsync(saved => saved is [_, { Status: "Failed" }]);

        var span = HandlerSpans("FailingHandler").First();
        Assert.Equal(ActivityStatusCode.Error, span.Status);
        Assert.Contains(span.Events, recorded => recorded.Name == "exception");
    }

    [Fact]
    public async Task An_event_saved_outside_any_trace_starts_one_when_published_which_looking_for_it_is_not_in()
    {
        var id = await AddAsync(NewVideo());
        await WaitForEventsAsync(saved => saved is [{ Status: "Succeeded" }]);
        await Traces.WaitForAsync(spans => spans.Any(span => span.OperationName == "Publish VideoCreatedEvent"));
        Traces.Clear();

        // A save outside any trace wakes the publisher, which reads, publishes and marks.
        await ChangeAsync(id, video => video.JobClaimed(JobKind.Details, _clock));
        await Traces.WaitForAsync(spans => spans.Any(span => span.OperationName == "Publish JobClaimedEvent"));

        var publishing = Assert.Single(Traces.Spans, span => span.ParentId is null);
        Assert.Equal("Publish JobClaimedEvent", publishing.OperationName);
        Assert.All(Traces.Spans, span => Assert.Equal(publishing.TraceId, span.TraceId));
    }

    protected override void Register(IServiceCollection services) =>
        services.AddTransient<INotificationHandler<VideoDeletingEvent>, FailingHandler>();

    // Other apps running in the test process share the source, so only this run's are told apart by running alone.
    private IEnumerable<Activity> HandlerSpans(string handler) => Traces.Spans.Where(span =>
        span.Source.Name == ApplicationTelemetry.Name && span.OperationName == handler);

    private Video NewVideo() => Video.Create(new ProviderVideoId(Provider.YouTube, "BaOAjmj1Sdk"), _clock);
}
