namespace Videomatic.Application.Videos;

/// <summary>One kind of Job, run one at a time: what its worker sends for it, and how often.</summary>
internal interface IJobLane
{
    static abstract JobKind Kind { get; }

    /// <summary>The least time from the start of one Job to the start of the next.</summary>
    static abstract TimeSpan TimeBetweenStarts { get; }

    /// <summary>
    /// The work of one attempt. Forbidden means the Job gives up at once; unavailable that the attempt was
    /// cut short from outside and is handed back unused.
    /// </summary>
    static abstract ICommand<Result> CommandFor(VideoId videoId);
}
