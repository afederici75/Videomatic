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
        await RunAsync(() => Result.Success());

        Assert.Equal(1, await SavedAsync());
    }

    [Fact]
    public async Task What_a_refused_command_saves_is_undone()
    {
        await RunAsync(() => Result.Error("refused"));

        Assert.Equal(0, await SavedAsync());
    }

    [Fact]
    public async Task What_a_crashed_command_saves_is_undone()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(() => throw new InvalidOperationException()));

        Assert.Equal(0, await SavedAsync());
    }

    private async Task RunAsync(Func<Result> end)
    {
        await using var scope = App.Services.CreateAsyncScope();
        var videos = scope.ServiceProvider.GetRequiredService<IRepository<Video>>();
        var behavior = new UnitOfWorkBehavior<StoppedCommand, Result>();

        await behavior.Handle(
            new StoppedCommand(),
            async cancellationToken =>
            {
                var id = new ProviderVideoId(Provider.YouTube, "BaOAjmj1Sdk");
                await videos.AddAsync(Video.Create(id, TimeProvider.System), cancellationToken);
                return end();
            },
            Cancellation);
    }

    private async Task<int> SavedAsync()
    {
        await using var scope = App.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IReadRepository<Video>>().CountAsync(Cancellation);
    }
}
