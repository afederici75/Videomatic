using Microsoft.Extensions.DependencyInjection;
using Videomatic.Application.Videos;
using Videomatic.Application.Videos.Services;
using Videomatic.Domain.Videos.ValueObjects;

namespace Videomatic.Tests.Infrastructure.YouTube;

/// <summary>
/// One short video, asked of the real YouTube with the installed <c>yt-dlp</c>. It runs only when asked:
/// <c>VIDEOMATIC_REAL_YOUTUBE=1 dotnet test</c>.
/// </summary>
public sealed class RealYouTubeFixture(PostgresContainer postgres) : ApiTest(postgres)
{
    protected override string? YtDlpPath => "yt-dlp";

    [Fact]
    public async Task The_details_of_a_short_video_are_fetched()
    {
        Assert.SkipUnless(
            Environment.GetEnvironmentVariable(Switch) == "1", $"Asks the real YouTube; set {Switch}=1 to run it.");
        var fetcher = App.Services.GetRequiredService<IVideoProvider>();

        var result = await fetcher.FetchDetailsAsync(ProviderVideoId.Parse("jNQXAC9IVRw"), Cancellation);

        Assert.True(result.IsSuccess, string.Join(' ', result.Errors));
        Assert.Equal("Me at the zoo", result.Value.Title);
        Assert.Equal("jawed", result.Value.Channel);
        Assert.Equal(new DateOnly(2005, 4, 23), result.Value.Uploaded);
        Assert.Equal(TimeSpan.FromSeconds(19), result.Value.Duration);
    }

    private const string Switch = "VIDEOMATIC_REAL_YOUTUBE";
}
