using Videomatic.Domain.Videos.ValueObjects;
using Ardalis.Result;
using Videomatic.SharedKernel;
using Microsoft.Extensions.DependencyInjection;
using Videomatic.Cli;
using Videomatic.SharedKernel.CQRS;

namespace Videomatic.Tests.Cli;

/// <summary>The command line's own handlers, for what nothing typed asks of them yet.</summary>
public sealed class SendingFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    [Fact]
    public async Task A_query_for_one_video_reaches_the_app_with_its_id()
    {
        await using var services = new ServiceCollection()
            .AddCli(new SignIn(App.Address, AccessToken))
            .BuildServiceProvider();
        var sender = services.GetRequiredService<ISender>();
        await sender.Send(new SubmitVideoCommand("https://youtu.be/BaOAjmj1Sdk"), Cancellation);
        var second = await sender.Send(new SubmitVideoCommand("https://youtu.be/-aOAjmj1S_k"), Cancellation);

        var found = await sender.Send(new GetVideoQuery(second.Value.Id), Cancellation);

        Assert.Equal("-aOAjmj1S_k", found.Value.ProviderVideoId);
    }

    [Fact]
    public async Task A_video_the_library_does_not_have_is_not_found()
    {
        await using var services = new ServiceCollection()
            .AddCli(new SignIn(App.Address, AccessToken))
            .BuildServiceProvider();

        var found = await services.GetRequiredService<ISender>()
            .Send(new GetVideoQuery(new VideoId(12345)), Cancellation);

        Assert.Equal((ResultStatus.NotFound, "There is no such Video."), (found.Status, found.RefusalMessage()));
    }
}
