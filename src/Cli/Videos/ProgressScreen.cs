using System.Globalization;
using Spectre.Console;
using Spectre.Console.Rendering;
using Videomatic.Domain.Jobs.Enumerations;

namespace Videomatic.Cli.Videos;

/// <summary>What watching an Import shows: the title, a line for each Job, and what to know besides.</summary>
internal static class ProgressScreen
{
    private const string Spinner = "⠋⠙⠹⠸⠼⠴⠦⠧⠇⠏";
    private const string DetailsLane = nameof(Lane.Details);
    private const int NameWidth = 10;
    private const int SecondsPerMinute = 60;

    private static readonly Style Done = new(Color.Green);
    private static readonly Style Wrong = new(Color.Red);
    private static readonly Style Busy = new(Color.Aqua);
    private static readonly Style Quiet = new(decoration: Decoration.Dim);
    private static readonly Style Strong = new(decoration: Decoration.Bold);

    /// <param name="video">How the Video was last seen; nothing before the first look.</param>
    /// <param name="youTubeId">Shown until the title is known.</param>
    /// <param name="notice">What stands between the command line and the app, if anything.</param>
    public static IRenderable Draw(GetVideoResponse? video, string youTubeId, string? notice, int frame)
    {
        var lines = new List<IRenderable>
        {
            new Text(Shown.Line(video?.Title ?? youTubeId), Strong),
            Details(video, frame),
        };
        if (notice is not null)
        {
            lines.Add(new Text(Shown.Line(notice), Wrong));
        }

        return new Rows(lines);
    }

    public static VideoJobItem? DetailsJob(GetVideoResponse? video) =>
        video?.Jobs.FirstOrDefault(job => job.Lane == DetailsLane);

    private static Paragraph Details(GetVideoResponse? video, int frame)
    {
        var job = DetailsJob(video);
        if (job?.State == nameof(JobState.Succeeded))
        {
            return Line("✓", Done, Seconds(job.Duration), Quiet);
        }

        if (job?.State == nameof(JobState.Failed))
        {
            // Until the Video is Failed too, something stands in the way, which the reason names.
            var why = video!.Reason is { } reason && reason != job.Error ? $"{job.Error} {reason}" : job.Error;
            return Line("✗", Wrong, why, Wrong);
        }

        if (job?.State == nameof(JobState.Running))
        {
            var attempt = job.Attempt > 1 ? $"attempt {job.Attempt}" : null;
            return Line(Spinner[frame % Spinner.Length].ToString(), Busy, attempt, Quiet);
        }

        return Line("·", Quiet, video?.Reason, Quiet);
    }

    private static Paragraph Line(string mark, Style marked, string? besides, Style style)
    {
        var line = new Paragraph();
        line.Append("  ");
        line.Append(mark, marked);
        line.Append($" {DetailsLane,-NameWidth}");
        line.Append(Shown.Line(besides), style);
        return line;
    }

    private static string? Seconds(TimeSpan? duration)
    {
        if (duration is not { } took)
        {
            return null;
        }

        var seconds = (long)Math.Round(took.TotalSeconds);
        return seconds < SecondsPerMinute
            ? string.Create(CultureInfo.InvariantCulture, $"{seconds}s")
            : string.Create(
                CultureInfo.InvariantCulture, $"{seconds / SecondsPerMinute}m {seconds % SecondsPerMinute:00}s");
    }
}
