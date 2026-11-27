namespace Videomatic.Application.Videos.Queries;

/// <summary>One Job of a Video being watched.</summary>
/// <param name="Attempt">The attempt under way, or the latest one; zero before the first.</param>
/// <param name="Duration">How long the attempt that ended it took.</param>
/// <param name="Error">Why it last stopped short of succeeding.</param>
public sealed record VideoJobItem(string Lane, string State, int Attempt, TimeSpan? Duration, string? Error)
{
    public static VideoJobItem From(Job job) =>
        new(job.Lane.ToString(), job.State.ToString(), job.Attempts, job.Duration, job.LastError);
}
