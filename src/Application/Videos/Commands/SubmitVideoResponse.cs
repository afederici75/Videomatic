namespace Videomatic.Application.Videos.Commands;

/// <summary>The Video a submission added, or started over.</summary>
public sealed record SubmitVideoResponse(
    VideoId Id, string Provider, string ProviderVideoId, string Address, string State)
{
    public static SubmitVideoResponse From(Video video) => new(
        video.Id,
        video.ProviderVideoId.ProviderName,
        video.ProviderVideoId.Value,
        video.ProviderVideoId.ToAddress(),
        video.State.ToString());
}
