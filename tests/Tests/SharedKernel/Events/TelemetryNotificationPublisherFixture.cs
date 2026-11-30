using System.Diagnostics;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Videomatic.Application;
using Videomatic.Domain.Videos;
using Videomatic.Domain.Videos.Enumerations;
using Videomatic.Domain.Videos.Events;
using Videomatic.Domain.Videos.ValueObjects;

namespace Videomatic.Tests.SharedKernel.Events;

/// <summary>What is recorded of each event handler, and of looking for events.</summary>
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
    public async Task Looking_for_events_and_marking_them_leaves_no_trace()
    {
        var id = await AddAsync(NewVideo());
        await WaitForEventsAsync(saved => saved is [{ Status: "Succeeded" }]);
        Traces.Clear();

        // A save outside any trace wakes the publisher, which reads, publishes and marks.
        await ChangeAsync(id, video => video.JobClaimed(JobKind.Details, _clock));
        await WaitForEventsAsync(saved => saved is [_, { Status: "Succeeded" }]);

        Assert.Equal(["LogJobClaimedHandler"], Traces.Spans.Select(span => span.OperationName));
    }

    protected override void Register(IServiceCollection services) =>
        services.AddTransient<INotificationHandler<VideoDeletingEvent>, FailingHandler>();

    // Other apps running in the test process share the source, so only this run's are told apart by running alone.
    private IEnumerable<Activity> HandlerSpans(string handler) => Traces.Spans.Where(span =>
        span.Source.Name == ApplicationTelemetry.Name && span.OperationName == handler);

    private Video NewVideo() => Video.Create(new ProviderVideoId(Provider.YouTube, "BaOAjmj1Sdk"), _clock);
}
