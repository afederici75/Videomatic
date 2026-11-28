using Videomatic.Domain.Videos;
using Videomatic.Domain.Videos.Enumerations;
using Videomatic.Domain.Videos.ValueObjects;
using Videomatic.SharedKernel;

namespace Videomatic.Tests.Domain.Videos;

public sealed class VideoFixture
{
    private static readonly ProviderVideoId Id = new(Provider.YouTube, "BaOAjmj1Sdk");

    [Fact]
    public void A_new_video_is_submitted()
    {
        var video = Video.Create(Id);

        Assert.Equal(VideoState.Submitted, video.State);
        Assert.Equal(Id, video.ProviderVideoId);
    }

    [Fact]
    public void A_video_needs_the_providers_id()
    {
        Assert.Throws<DomainException>(() => Video.Create(null!));
    }
}
