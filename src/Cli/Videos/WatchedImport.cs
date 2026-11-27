using Spectre.Console;
using Spectre.Console.Rendering;
using Videomatic.Domain.Jobs.Enumerations;
using Videomatic.Domain.Videos.Enumerations;

namespace Videomatic.Cli.Videos;

/// <summary>
/// Shows an Import until it fails or its note is written. Stopping to watch never stops the Import.
/// </summary>
public sealed class WatchedImport(
    TextWriter output, TextWriter error, ISender sender, TimeProvider timeProvider)
{
    // Wide enough that no line of the final screen is broken when it is not going to a terminal.
    private const int UnbrokenWidth = 4000;

    // How often progress is asked for.
    private static readonly TimeSpan BetweenLooks = TimeSpan.FromSeconds(1);

    private readonly TextWriter _output = output ?? throw new ArgumentNullException(nameof(output));
    private readonly TextWriter _error = error ?? throw new ArgumentNullException(nameof(error));
    private readonly ISender _sender = sender ?? throw new ArgumentNullException(nameof(sender));
    private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

    /// <returns>The exit code that says how it ended.</returns>
    public async Task<int> Watch(SubmitVideoResponse submitted, CancellationToken cancellationToken)
    {
        var console = AnsiConsole.Create(new AnsiConsoleSettings { Out = new AnsiConsoleOutput(_output) });
        // A terminal can be drawn over as things change; anything else gets only how it ended.
        var live = console.Profile.Capabilities.Interactive;
        if (!live)
        {
            console.Profile.Width = UnbrokenWidth;
        }

        var seen = new ProgressLook(null, null, 0);
        try
        {
            if (live)
            {
                await console.Live(Draw(submitted, seen))
                    .Overflow(VerticalOverflow.Visible)
                    .StartAsync(screen => Follow(
                        submitted,
                        now =>
                        {
                            seen = now;
                            screen.UpdateTarget(Draw(submitted, now));
                            return Task.CompletedTask;
                        },
                        cancellationToken));
            }
            else
            {
                await Follow(
                    submitted,
                    async now =>
                    {
                        // Said once, when the trouble starts.
                        if (now.Notice is not null && seen.Notice is null)
                        {
                            await _output.Say(now.Notice, cancellationToken);
                        }

                        seen = now;
                    },
                    cancellationToken);
                console.Write(Draw(submitted, seen with { Notice = null }));
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            if (!live)
            {
                console.Write(Draw(submitted, seen with { Notice = null }));
            }

            await _output.Say(Messages.StoppedWatching, CancellationToken.None);
            return ExitCode.Error;
        }

        if (seen.Video is null)
        {
            await _error.Say(Messages.VideoGone, cancellationToken);
            return ExitCode.Error;
        }

        if (seen.Video.State == nameof(VideoState.Failed))
        {
            await _output.Say(Messages.Failed(submitted.ProviderVideoId), cancellationToken);
            return ExitCode.ImportFailed;
        }

        await _output.Say(Messages.NoteWritten, cancellationToken);
        return ExitCode.Success;
    }

    private static IRenderable Draw(SubmitVideoResponse submitted, ProgressLook seen) =>
        ProgressScreen.Draw(seen.Video, submitted.ProviderVideoId, seen.Notice, seen.Frame);

    private static bool IsOver(GetVideoResponse video) => video.State == nameof(VideoState.Failed)
        || ProgressScreen.DetailsJob(video)?.State == nameof(JobState.Succeeded);

    // Ends when the Import is over, or the app no longer knows the Video, which leaves nothing seen.
    private async Task Follow(
        SubmitVideoResponse submitted, Func<ProgressLook, Task> show, CancellationToken cancellationToken)
    {
        GetVideoResponse? video = null;
        for (var frame = 0; ; frame++)
        {
            string? notice = null;
            try
            {
                var answer = await _sender.Send(new GetVideoQuery(submitted.Id), cancellationToken);
                video = answer.IsSuccessful() ? answer.Value : null;
                if (video is null)
                {
                    await show(new ProgressLook(null, null, frame));
                    return;
                }
            }
            catch (CommandFailedException trouble) when (trouble.IsUnreachable)
            {
                notice = Messages.StillTrying(trouble.Message);
            }

            await show(new ProgressLook(video, notice, frame));
            if (notice is null && video is not null && IsOver(video))
            {
                return;
            }

            await Task.Delay(BetweenLooks, _timeProvider, cancellationToken);
        }
    }
}
