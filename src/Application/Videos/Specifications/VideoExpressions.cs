using System.Linq.Expressions;

namespace Videomatic.Application.Videos.Specifications;

/// <summary>Conditions on Videos that more than one specification asks.</summary>
internal static class VideoExpressions
{
    public static Expression<Func<Video, bool>> KnownAs(ProviderVideoId id) => video =>
        video.ProviderVideoId.Provider == id.Provider && video.ProviderVideoId.Value == id.Value;
}
