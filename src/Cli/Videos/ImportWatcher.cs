using Videomatic.Cli.Generated;
using Videomatic.Domain.Videos.Enumerations;

namespace Videomatic.Cli.Videos;

/// <summary>Watches a submitted Video's Import, until its note is written or it fails.</summary>
/// <param name="api">The app.</param>
/// <param name="interval">How long to wait before asking it again.</param>
public sealed class ImportWatcher(IVideomaticApi api, TimeSpan interval)
{
    private readonly IVideomaticApi _api = api ?? throw new ArgumentNullException(nameof(api));

    /// <param name="added">The Video, as its submission gave it.</param>
    /// <param name="show">Given all there is to see, each time it is asked about.</param>
    /// <param name="cancellationToken">Stops the watching, and only that.</param>
    /// <returns>The command's exit code.</returns>
    public async Task<int> Watch(
        SubmitVideoCommand.Response added, Action<IReadOnlyList<string>> show, CancellationToken cancellationToken)
    {
        IReadOnlyList<string> lines = [added.ProviderVideoId];
        try
        {
            while (true)
            {
                try
                {
                    var video = await _api.GetVideo(added.Id, cancellationToken);
                    lines = [video.Title ?? video.ProviderVideoId, .. video.Jobs.Where(IsShown).Select(Line)];
                    if (video.State == nameof(VideoState.Failed))
                    {
                        show(lines);
                        return ExitCode.ImportFailed;
                    }

                    if (video.State != nameof(VideoState.Submitted))
                    {
                        show([.. lines, Messages.NoteWritten]);
                        return ExitCode.Success;
                    }

                    show(lines);
                }
                catch (AppUnreachableException unreachable)
                {
                    show([.. lines, Messages.TryingAgain(unreachable.Message)]);
                }

                await Task.Delay(interval, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            show([.. lines, Messages.StoppedWatching]);
            return ExitCode.Error;
        }
    }

    // The other Jobs do nothing yet.
    private static bool IsShown(GetVideoQuery.JobItem job) => job.Kind == nameof(JobKind.Details);

    private static string Line(GetVideoQuery.JobItem job)
    {
        var attempt = job.Attempts > 1 ? $"attempt {job.Attempts}" : null;
        var (mark, note) = job.State switch
        {
            nameof(JobState.Succeeded) => ("✓", job.Duration is { } took ? Shown(took) : null),
            nameof(JobState.Failed) => ("✗", job.Error),
            nameof(JobState.Running) => ("›", attempt),
            // Only one that has tried and failed has something to say.
            _ => ("·", job.Error is null ? null : $"waiting: {job.Error}"),
        };
        return $"  {mark} {job.Kind}   {note}".TrimEnd();
    }

    private static string Shown(TimeSpan duration) => duration.TotalMinutes < 1
        ? $"{duration.Seconds}s"
        : $"{(int)duration.TotalMinutes}m {duration.Seconds}s";
}
