using Videomatic.Application.Videos.Commands;

namespace Videomatic.Application.Videos;

/// <summary>The details Jobs, which ask the Provider about a video and write its note.</summary>
internal sealed class DetailsLane : IJobLane
{
    public static JobKind Kind => JobKind.Details;

    // Picked: downloads 5 to 10 s apart were tested and not refused, and nothing shorter was tried.
    public static TimeSpan TimeBetweenStarts => TimeSpan.FromSeconds(5);

    public static ICommand<Result> CommandFor(VideoId videoId) => new FetchDetailsCommand(videoId);
}
