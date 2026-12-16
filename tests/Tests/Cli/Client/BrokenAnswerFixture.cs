using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Videomatic.Cli;
using Videomatic.Cli.Client;
using Videomatic.Cli.Generated;
using Videomatic.Cli.Login;

namespace Videomatic.Tests.Cli.Client;

public sealed class BrokenAnswerFixture
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_submission_whose_answer_is_cut_short_is_reported_as_unreachable()
    {
        await using var app = await StandInApp.StartAsync(
            stand => stand.MapPost("/videos", async (HttpContext context) =>
            {
                context.Response.ContentType = "application/json";
                context.Response.ContentLength = 100;
                await context.Response.WriteAsync("""{"id":1,""", context.RequestAborted);
                await context.Response.Body.FlushAsync(context.RequestAborted);
                context.Abort();
            }),
            Cancellation);
        var api = Connect(app);

        var failure = await Assert.ThrowsAsync<CommandFailedException>(() =>
            api.SubmitVideo(new SubmitVideoCommand("https://youtu.be/BaOAjmj1Sdk"), Cancellation));

        Assert.StartsWith("Cannot reach the app", failure.Message);
    }

    [Fact]
    public async Task A_list_that_stops_arriving_is_given_up_on()
    {
        await using var app = await StandInApp.StartAsync(
            stand => stand.MapGet("/videos", async (HttpContext context) =>
            {
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsync("[", context.RequestAborted);
                await context.Response.Body.FlushAsync(context.RequestAborted);
                await Task.Delay(Timeout.InfiniteTimeSpan, context.RequestAborted);
            }),
            Cancellation);
        var api = Connect(app);

        var failure = await Assert.ThrowsAsync<CommandFailedException>(() => api.ListVideos(Cancellation));

        Assert.StartsWith("Cannot reach the app", failure.Message);
    }

    [Fact]
    public async Task An_app_served_under_a_path_is_asked_under_it()
    {
        await using var app = await StandInApp.StartAsync(
            stand => stand.MapGet("/videomatic/videos", () => new ListVideosQuery.Response([])), Cancellation);
        var api = AppClient.Connect(new SignIn(new Uri(app.Address, "videomatic/"), "token"));

        var list = await api.ListVideos(Cancellation);

        Assert.Empty(list.Items);
    }

    private static IVideomaticApi Connect(StandInApp app) =>
        AppClient.Connect(new SignIn(app.Address, "token"), patience: TimeSpan.FromSeconds(1));
}
