using Videomatic.SharedKernel.Behaviors;

namespace Videomatic.Application.Videos.Commands;

/// <summary>The Video a submitted address stands for.</summary>
public sealed record SubmitVideoResponse(
    int Id, string Provider, string ProviderVideoId, string Address, string State) : ITelemetryIds
{
    IEnumerable<KeyValuePair<string, object>> ITelemetryIds.TelemetryIds =>
    [
        new(nameof(VideoId), Id),
        new(
            nameof(Domain.Videos.ValueObjects.ProviderVideoId),
            Domain.Videos.ValueObjects.ProviderVideoId.Format(Provider, ProviderVideoId)),
    ];

    public static SubmitVideoResponse From(Video video) => new(
        video.Id.Value,
        video.ProviderVideoId.ProviderName,
        video.ProviderVideoId.Value,
        video.Address,
        video.State.ToString());
}
