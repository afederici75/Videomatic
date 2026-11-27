using Ardalis.Result;
using Microsoft.Extensions.DependencyInjection;
using Videomatic.Domain.Videos;
using Videomatic.Domain.Videos.Enumerations;
using Videomatic.Domain.Videos.ValueObjects;
using Videomatic.SharedKernel.Behaviors.UnitOfWork;
using Videomatic.SharedKernel.CQRS;

namespace Videomatic.Tests.SharedKernel.Behaviors;

public sealed class UnitOfWorkFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    [Fact]
    public async Task What_a_successful_command_saves_is_kept()
    {
        await Run(() => Result.Success());

        Assert.Equal(1, await Saved());
    }

    [Fact]
    public async Task What_a_refused_command_saves_is_undone()
    {
        await Run(() => Result.Error("refused"));

        Assert.Equal(0, await Saved());
    }

    [Fact]
    public async Task What_a_crashed_command_saves_is_undone()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => Run(() => throw new InvalidOperationException()));

        Assert.Equal(0, await Saved());
    }

    private async Task Run(Func<Result> end)
    {
        await using var scope = App.Services.CreateAsyncScope();
        var videos = scope.ServiceProvider.GetRequiredService<IRepository<Video>>();
        var behavior = new UnitOfWorkBehavior<StoppedCommand, Result>();

        await behavior.Handle(
            new StoppedCommand(),
            async cancellationToken =>
            {
                var id = new ProviderVideoId(Provider.YouTube, "BaOAjmj1Sdk");
                await videos.AddAsync(Video.Create(id, "https://youtu.be/BaOAjmj1Sdk"), cancellationToken);
                return end();
            },
            Cancellation);
    }

    private async Task<int> Saved()
    {
        await using var scope = App.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IReadRepository<Video>>().CountAsync(Cancellation);
    }
}
