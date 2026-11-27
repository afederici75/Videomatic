using Videomatic.Domain.Videos;
using Videomatic.Domain.Videos.Enumerations;
using Videomatic.Domain.Videos.ValueObjects;
using Videomatic.SharedKernel;

namespace Videomatic.Tests.Domain.Videos;

public sealed class VideoFixture
{
    private static readonly ProviderVideoId Id = new(Provider.YouTube, "BaOAjmj1Sdk");

    [Fact]
    public void A_new_video_is_importing()
    {
        var video = Video.Create(Id, "https://www.youtube.com/watch?v=BaOAjmj1Sdk");

        Assert.Equal(VideoState.Importing, video.State);
        Assert.Equal(Id, video.ProviderVideoId);
    }

    [Fact]
    public void A_video_needs_the_providers_id()
    {
        Assert.Throws<DomainException>(() => Video.Create(null!, "https://www.youtube.com/watch?v=BaOAjmj1Sdk"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void A_video_needs_an_address(string? address)
    {
        Assert.Throws<DomainException>(() => Video.Create(Id, address!));
    }
}
