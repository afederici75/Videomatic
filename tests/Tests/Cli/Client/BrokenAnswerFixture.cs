using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Videomatic.Cli;
using Videomatic.Cli.Client;
using Videomatic.Cli.Generated;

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
    public async Task An_app_served_under_a_path_is_asked_under_it()
    {
        await using var app = await StandInApp.StartAsync(
            stand => stand.MapGet("/videomatic/videos", () => new ListVideosQuery.Response([])), Cancellation);
        var api = AppClient.Connect(Options(new Uri(app.Address, "videomatic/")));

        var list = await api.ListVideos(Cancellation);

        Assert.Empty(list.Items);
    }

    private static IVideomaticApi Connect(StandInApp app) => AppClient.Connect(Options(app.Address));

    private static VideomaticOptions Options(Uri address) => new() { Address = address.ToString(), Token = "token" };
}
