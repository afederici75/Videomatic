using Microsoft.Extensions.DependencyInjection;
using Videomatic.Domain.Videos;
using Videomatic.Domain.Videos.Enumerations;
using Videomatic.Domain.Videos.ValueObjects;
using Videomatic.SharedKernel.CQRS;

namespace Videomatic.Tests.Infrastructure.Persistence;

public sealed class AuditFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    [Fact]
    public async Task A_saved_video_records_who_added_it_and_when()
    {
        using var client = App.CreateClient(AccessToken);
        // The database keeps microseconds, a little less than the clock gives.
        var before = TimeProvider.System.GetUtcNow().UtcDateTime.AddMilliseconds(-1);

        await client.PostAsJsonAsync("/videos", new { address = "https://youtu.be/BaOAjmj1Sdk" }, Cancellation);

        await using var scope = App.Services.CreateAsyncScope();
        var videos = scope.ServiceProvider.GetRequiredService<IReadRepository<Video>>();
        var video = Assert.Single(await videos.ListAsync(Cancellation));
        Assert.Equal("owner", video.CreatedBy);
        Assert.InRange(video.CreatedOn, before, TimeProvider.System.GetUtcNow().UtcDateTime);
        Assert.Null(video.UpdatedBy);
        Assert.Null(video.UpdatedOn);
        Assert.All(video.Jobs, job => Assert.Equal("owner", job.CreatedBy));
    }

    [Fact]
    public async Task What_is_saved_outside_a_request_says_the_app_did_it()
    {
        var id = await AddAsync(Video.Create(new ProviderVideoId(Provider.YouTube, "BaOAjmj1Sdk"), TimeProvider.System));

        await using var scope = App.Services.CreateAsyncScope();
        var videos = scope.ServiceProvider.GetRequiredService<IReadRepository<Video>>();
        Assert.Equal("videomatic", (await videos.GetByIdAsync(id, Cancellation))!.CreatedBy);
    }
}
