using Videomatic.Domain.Videos;
using Videomatic.SharedKernel.Telemetry;

namespace Videomatic.Application.Videos;

/// <summary>The Video a submitted address stands for, and whether submitting it is what added it.</summary>
public sealed record SubmittedVideo(Video Video, bool IsNew) : ITelemetryIds
{
    public IEnumerable<KeyValuePair<string, object>> TelemetryIds =>
    [
        new(nameof(VideoId), Video.Id.Value),
        new(nameof(ProviderVideoId), Video.ProviderVideoId.ToString()),
    ];
}
