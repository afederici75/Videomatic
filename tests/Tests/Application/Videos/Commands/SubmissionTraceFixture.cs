using System.Diagnostics;

namespace Videomatic.Tests.Application.Videos.Commands;

/// <summary>What the span of a submission says, from the request to the handler of its event.</summary>
[Collection(AloneCollection.Name)]
public sealed class SubmissionTraceFixture(PostgresContainer postgres) : OutboxTest(postgres)
{
    private const string Address = "https://youtu.be/BaOAjmj1Sdk?si=private";

    [Fact]
    public async Task A_submission_says_who_asked_for_which_video_and_how_it_ended()
    {
        using var client = App.CreateClient(AccessToken);
        Traces.Clear();

        var response = await client.PostAsJsonAsync("/videos", new { address = Address }, Cancellation);

        var id = (await response.Content.ReadFromJsonAsync<SubmitVideoCommand.Response>(Json.Options, Cancellation))!.Id;
        await Traces.WaitForAsync(spans => spans.Any(span => span.OperationName == "ImportStartedHandler"));
        var command = Span("SubmitVideoCommand");
        Assert.Equal(
            ["owner", "Created", id.Value, "youtube", "BaOAjmj1Sdk"],
            new[] { "user.name", "outcome", "videomatic.video.id", "videomatic.video.provider", "videomatic.video.provider_id" }
                .Select(command.GetTagItem));
        var handler = Span("ImportStartedHandler");
        Assert.Equal(
            [id.Value, "youtube", "BaOAjmj1Sdk"],
            new[] { "videomatic.video.id", "videomatic.video.provider", "videomatic.video.provider_id" }
                .Select(handler.GetTagItem));
    }

    [Fact]
    public async Task A_duplicate_says_which_video_and_why_it_was_refused()
    {
        using var client = App.CreateClient(AccessToken);
        var first = await client.PostAsJsonAsync("/videos", new { address = Address }, Cancellation);
        var id = (await first.Content.ReadFromJsonAsync<SubmitVideoCommand.Response>(Json.Options, Cancellation))!.Id;
        await Traces.WaitForAsync(spans => spans.Any(span => span.OperationName == "SubmitVideoCommand"));
        Traces.Clear();

        await client.PostAsJsonAsync("/videos", new { address = Address }, Cancellation);
        await Traces.WaitForAsync(spans => spans.Any(span => span.OperationName == "SubmitVideoCommand"));

        var command = Span("SubmitVideoCommand");
        Assert.Equal("BaOAjmj1Sdk", command.GetTagItem("videomatic.video.provider_id"));
        Assert.Equal(id.Value, command.GetTagItem("videomatic.video.id"));
        Assert.Equal("Conflict", command.GetTagItem("outcome"));
        Assert.Equal((ActivityStatusCode.Error, "Already in the library."), (command.Status, command.StatusDescription));
    }

    [Fact]
    public async Task An_address_that_names_no_video_says_why_without_repeating_it()
    {
        using var client = App.CreateClient(AccessToken);
        Traces.Clear();

        await client.PostAsJsonAsync("/videos", new { address = "https://example.org/private" }, Cancellation);
        await Traces.WaitForAsync(spans => spans.Any(span => span.OperationName == "SubmitVideoCommand"));

        var command = Span("SubmitVideoCommand");
        Assert.Equal("Only YouTube addresses and IDs are accepted.", command.StatusDescription);
        Assert.Null(command.GetTagItem("videomatic.video.provider_id"));
        Assert.DoesNotContain(
            Traces.Spans.SelectMany(span => span.TagObjects),
            tag => tag.Value?.ToString()?.Contains("private", StringComparison.Ordinal) == true);
    }

    private Activity Span(string name) => Assert.Single(Traces.Spans, span => span.OperationName == name);
}
