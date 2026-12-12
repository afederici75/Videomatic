using Videomatic.SharedKernel;
using Videomatic.Domain.Videos.ValueObjects;

namespace Videomatic.Tests.Domain.Videos;

public sealed class ProviderVideoIdFixture
{
    [Fact]
    public void Parsing_what_names_no_video_throws()
    {
        Assert.Throws<DomainException>(() => ProviderVideoId.Parse("nonsense"));
    }

    [Fact]
    public void The_address_of_a_youtube_video_is_its_watch_page()
    {
        var id = ProviderVideoId.Parse("https://youtu.be/BaOAjmj1Sdk?t=42");

        Assert.Equal("https://www.youtube.com/watch?v=BaOAjmj1Sdk", id.ToAddress());
    }
}
