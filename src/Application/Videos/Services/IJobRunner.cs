namespace Videomatic.Application.Videos.Services;

/// <summary>
/// How one kind of Job does its work. Its worker starts the Jobs one at a time and saves how each attempt
/// went, without knowing what the work is.
/// </summary>
public interface IJobRunner
{
    static abstract JobKind Kind { get; }

    /// <summary>The least time from the start of one Job to the start of the next.</summary>
    static abstract TimeSpan TimeBetweenStarts { get; }

    /// <summary>
    /// Makes one attempt. Forbidden means the Job gives up at once; unavailable that the attempt was cut
    /// short from outside and is handed back unused; any other failure that it may be tried again.
    /// </summary>
    Task<Result> RunAsync(VideoId videoId, CancellationToken cancellationToken);
}
