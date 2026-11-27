using Microsoft.Extensions.DependencyInjection;
using Videomatic.Application.Videos;
using Videomatic.Domain.Videos.ValueObjects;

namespace Videomatic.Tests.Infrastructure.YouTube;

/// <summary>
/// One short video, asked of the real YouTube with the installed <c>yt-dlp</c>. It runs only when asked:
/// <c>VIDEOMATIC_REAL_YOUTUBE=1 dotnet test</c>.
/// </summary>
public sealed class RealYouTubeFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    private const string Asked = "VIDEOMATIC_REAL_YOUTUBE";

    [Fact]
    public async Task The_details_of_a_short_video_are_fetched()
    {
        Assert.SkipUnless(
            Environment.GetEnvironmentVariable(Asked) == "1", $"Asks the real YouTube; set {Asked}=1 to run it.");
        await StopApp();
        await using var app = RunningApp.Start(Settings with { Provider = null });
        var id = ProviderVideoId.Parse("jNQXAC9IVRw");

        var details = await app.Services.GetRequiredService<IVideoDetailsFetcher>()
            .Fetch(id, id.ToAddress(), Cancellation);

        Assert.True(details.IsSuccess, string.Join(' ', details.Errors));
        Assert.Equal("Me at the zoo", details.Value.Title);
        Assert.Equal("jawed", details.Value.Channel);
        Assert.Equal(new DateOnly(2005, 4, 23), details.Value.Uploaded);
        Assert.Equal(TimeSpan.FromSeconds(19), details.Value.Duration);
    }
}
