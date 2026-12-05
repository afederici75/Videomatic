using Ardalis.Result;
using Microsoft.Extensions.DependencyInjection;
using Videomatic.Domain.Videos;
using Videomatic.Domain.Videos.Enumerations;
using Videomatic.Domain.Videos.ValueObjects;

namespace Videomatic.Tests.Application.Videos.Services;

public sealed class DetailsJobRunnerFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    [Fact]
    public async Task A_video_that_has_its_details_is_left_as_it_is_and_the_log_says_why()
    {
        var video = Video.Create(new ProviderVideoId(Provider.YouTube, "BaOAjmj1Sdk"), TimeProvider.System);
        var id = await AddAsync(video);
        await ChangeAsync(id, saved =>
        {
            saved.JobClaimed(JobKind.Details, TimeProvider.System);
            saved.DetailsFetched(new NoteLocation("Videomatic/Videos/Tides.md"), TimeProvider.System);
        });

        var result = await RunAsync(id);

        Assert.True(result.IsSuccess);
        Assert.Empty(YouTube.Asked);
        Assert.Empty(Directory.GetFileSystemEntries(Vault.At("Videomatic/Videos")));
        Assert.Contains(
            Logs.Entries,
            entry => entry.Message == $"The details of Video {id} were not fetched, as it is DetailsFetched");
    }

    [Fact]
    public async Task A_video_that_is_not_there_is_not_found()
    {
        var result = await RunAsync(new VideoId(404));

        Assert.Equal(ResultStatus.NotFound, result.Status);
        Assert.Empty(Directory.GetFileSystemEntries(Vault.At("Videomatic/Videos")));
    }

    // As its worker runs it.
    private async Task<Result> RunAsync(VideoId id)
    {
        await using var scope = App.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<DetailsJobRunner>().RunAsync(id, Cancellation);
    }
}
