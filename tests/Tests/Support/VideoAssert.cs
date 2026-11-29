using Videomatic.Domain.Videos;
using Videomatic.Domain.Videos.Enumerations;
using Videomatic.SharedKernel;
using Videomatic.SharedKernel.Events;

namespace Videomatic.Tests.Support;

/// <summary>What the tests of a Video look at, and how they see that a change was refused.</summary>
public static class VideoAssert
{
    public static Job JobOf(Video video, JobKind kind) => video.Jobs.Single(job => job.Kind == kind);

    public static IReadOnlyList<IDomainEvent> EventsOf(Video video) => ((IHasDomainEvents)video).DomainEvents;

    /// <summary>The change throws, and leaves everything as it was.</summary>
    public static void AssertRefused(Video video, Action<Video> change)
    {
        var before = Everything(video);

        Assert.Throws<DomainException>(() => change(video));

        Assert.Equal(before, Everything(video));
    }

    // Everything a refused change could have touched.
    private static object?[] Everything(Video video) =>
    [
        video.State,
        video.Version,
        video.NoteLocation,
        video.FailureReason,
        EventsOf(video).Count,
        .. video.Jobs.Select(job => (object)(
            job.Kind, job.State, job.Attempts, job.EarliestStart, job.LeaseUntil, job.StartedOn, job.Duration,
            job.Progress, job.LastError)),
    ];
}
