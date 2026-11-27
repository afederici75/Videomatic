using Microsoft.Extensions.DependencyInjection;
using Videomatic.Cli;
using Videomatic.SharedKernel.CQRS;

namespace Videomatic.Tests.Cli;

/// <summary>The command line's own handlers, for what nothing typed asks of them yet.</summary>
public sealed class SendingFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    [Fact]
    public async Task A_filtered_query_reaches_the_app_with_its_filter()
    {
        await using var services = new ServiceCollection()
            .AddCli(new SignIn(App.Address, AccessToken))
            .BuildServiceProvider();
        var sender = services.GetRequiredService<ISender>();
        await sender.Send(new SubmitVideoCommand("https://youtu.be/BaOAjmj1Sdk"), Cancellation);
        await sender.Send(new SubmitVideoCommand("https://youtu.be/-aOAjmj1S_k"), Cancellation);

        var videos = await sender.Send(new ListVideosQuery("https://youtu.be/-aOAjmj1S_k"), Cancellation);

        var found = new List<string>();
        await foreach (var video in videos.WithCancellation(Cancellation))
        {
            found.Add(video.ProviderVideoId);
        }

        Assert.Equal(["-aOAjmj1S_k"], found);
    }

    [Fact]
    public async Task A_filter_the_app_refuses_is_explained()
    {
        await using var services = new ServiceCollection()
            .AddCli(new SignIn(App.Address, AccessToken))
            .BuildServiceProvider();
        var sender = services.GetRequiredService<ISender>();

        var failure = await Assert.ThrowsAsync<CommandFailedException>(
            () => sender.Send(new ListVideosQuery("nonsense"), Cancellation));

        Assert.Equal("Only YouTube addresses and IDs are accepted.", failure.Message);
    }
}
