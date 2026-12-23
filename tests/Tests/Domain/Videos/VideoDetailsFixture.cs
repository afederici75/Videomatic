using Videomatic.Domain.Videos.ValueObjects;
using Videomatic.SharedKernel;

namespace Videomatic.Tests.Domain.Videos;

public sealed class VideoDetailsFixture
{
    [Fact]
    public void Details_are_trimmed_and_a_blank_channel_is_none()
    {
        var details = new VideoDetails("  Tides  ", "  ", new DateOnly(2026, 10, 14), TimeSpan.FromSeconds(724));

        Assert.Equal(("Tides", null), (details.Title, details.Channel));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void Details_need_a_title(string? title) =>
        Assert.Throws<DomainException>(() => new VideoDetails(title!, null, null, null));

    [Fact]
    public void Details_with_the_same_values_are_the_same()
    {
        Assert.Equal(
            new VideoDetails("Tides", "Kitchen Table", null, TimeSpan.FromSeconds(1)),
            new VideoDetails(" Tides ", "Kitchen Table", null, TimeSpan.FromSeconds(1)));
    }
}
