using System.Collections.Concurrent;
using Ardalis.Result;
using Videomatic.Application.Videos.Services;
using Videomatic.Domain.Videos.ValueObjects;

namespace Videomatic.Tests.Support;

/// <summary>
/// Stands in for YouTube's audio. Unless told otherwise it gives every video, in two steps, and leaves a file
/// named after its ID in the audio folder. A test can queue up answers, which are given one at a time before that.
/// </summary>
public sealed class FakeAudioDownloader(string audioFolder) : IAudioDownloader
{
    private const int HalfWay = 50;
    private const int Done = 100;

    private readonly ConcurrentQueue<Func<ProviderVideoId, Func<int, Task>, CancellationToken, Task<Result>>> _next = new();
    private readonly ConcurrentQueue<string> _asked = new();

    /// <summary>The YouTube IDs asked for, in order.</summary>
    public IReadOnlyList<string> Asked => [.. _asked];

    /// <summary>The next download is refused for good, as for a removed video.</summary>
    public void RefusesNext(string reason) =>
        _next.Enqueue((_, _, _) => Task.FromResult(Result.Invalid(new ValidationError(reason))));

    /// <summary>The next download fails, for the reason given, as when YouTube cannot be reached.</summary>
    public void FailsNext(string reason) => _next.Enqueue((_, _, _) => Task.FromResult(Result.Error(reason)));

    /// <summary>The next download gets as far as the percent given, and goes no further until the test says so.</summary>
    public HeldDownload HoldsNextAt(int percent)
    {
        var held = new HeldDownload();
        _next.Enqueue(async (id, progress, cancellationToken) =>
        {
            await progress(percent);
            held.Reached.SetResult();
            await held.Released.Task.WaitAsync(cancellationToken);
            return Finish(id);
        });
        return held;
    }

    public async Task<Result> DownloadAsync(
        ProviderVideoId providerVideoId, Func<int, Task> progress, CancellationToken cancellationToken)
    {
        _asked.Enqueue(providerVideoId.Value);
        if (_next.TryDequeue(out var answer))
        {
            return await answer(providerVideoId, progress, cancellationToken);
        }

        await progress(HalfWay);
        await progress(Done);
        return Finish(providerVideoId);
    }

    private Result Finish(ProviderVideoId providerVideoId)
    {
        File.WriteAllText(Path.Combine(audioFolder, $"{providerVideoId.Value}.opus"), "audio");
        return Result.Success();
    }

    /// <summary>A download the test holds at a percent.</summary>
    public sealed class HeldDownload
    {
        /// <summary>Completed once the download has told how far it got.</summary>
        public TaskCompletionSource Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Released { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Release() => Released.SetResult();
    }
}
