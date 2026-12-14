using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Videomatic.Cli;
using Videomatic.SharedKernel.CQRS;

namespace Videomatic.Tests.Cli;

public sealed class BrokenAnswerFixture
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_submission_whose_answer_is_cut_short_is_reported_as_unreachable()
    {
        await using var app = await StandInApp.Start(
            stand => stand.MapPost("/videos", async (HttpContext context) =>
            {
                context.Response.ContentType = "application/json";
                context.Response.ContentLength = 100;
                await context.Response.WriteAsync("""{"id":1,""", context.RequestAborted);
                await context.Response.Body.FlushAsync(context.RequestAborted);
                context.Abort();
            }),
            Cancellation);
        await using var services = Connect(app);

        var failure = await Assert.ThrowsAsync<CommandFailedException>(() => services
            .GetRequiredService<ISender>()
            .Send(new SubmitVideoCommand("https://youtu.be/BaOAjmj1Sdk"), Cancellation));

        Assert.StartsWith("Cannot reach the app", failure.Message);
    }

    [Fact]
    public async Task A_list_that_stops_arriving_is_given_up_on()
    {
        await using var app = await StandInApp.Start(
            stand => stand.MapGet("/videos", async (HttpContext context) =>
            {
                context.Response.ContentType = "application/json";
                await context.Response.WriteAsync("[", context.RequestAborted);
                await context.Response.Body.FlushAsync(context.RequestAborted);
                await Task.Delay(Timeout.InfiniteTimeSpan, context.RequestAborted);
            }),
            Cancellation);
        await using var services = Connect(app);

        var failure = await Assert.ThrowsAsync<CommandFailedException>(() => services
            .GetRequiredService<ISender>()
            .Send(new ListVideosQuery(), Cancellation));

        Assert.StartsWith("Cannot reach the app", failure.Message);
    }

    [Fact]
    public async Task An_app_served_under_a_path_is_asked_under_it()
    {
        await using var app = await StandInApp.Start(
            stand => stand.MapGet("/videomatic/videos", () => Array.Empty<ListVideosQuery.Item>()), Cancellation);
        await using var services = new ServiceCollection()
            .AddCli(new SignIn(new Uri(app.Address, "videomatic/"), "token"))
            .BuildServiceProvider();

        var list = await services.GetRequiredService<ISender>().Send(new ListVideosQuery(), Cancellation);

        Assert.Empty(list.Value);
    }

    private static ServiceProvider Connect(StandInApp app) => new ServiceCollection()
        .AddCli(new SignIn(app.Address, "token"), patience: TimeSpan.FromSeconds(1))
        .BuildServiceProvider();
}
