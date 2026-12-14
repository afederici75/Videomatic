using System.Collections.Concurrent;
using Ardalis.Result;
using Videomatic.Application.Videos;
using Videomatic.Application.Videos.Services;
using Videomatic.Domain.Videos.ValueObjects;

namespace Videomatic.Tests.Support;

/// <summary>
/// Stands in for YouTube. Unless told otherwise it knows every video, each with a title naming its ID.
/// A test can queue up answers, which are given one at a time before that.
/// </summary>
public sealed class FakeProvider : IVideoProvider
{
    private readonly ConcurrentQueue<Func<CancellationToken, Task<Result<VideoDetails>>>> _next = new();
    private readonly ConcurrentQueue<string> _asked = new();
    private Func<ProviderVideoId, VideoDetails> _otherwise = id => Details($"Video {id.Value}");

    /// <summary>The YouTube IDs asked about, in order.</summary>
    public IReadOnlyList<string> Asked => [.. _asked];

    public static VideoDetails Details(string title) =>
        new(title, "Kitchen Table Science", new DateOnly(2026, 10, 14), TimeSpan.FromSeconds(724));

    /// <summary>What every video is from now on.</summary>
    public void Answers(VideoDetails details) => _otherwise = _ => details;

    /// <summary>The next question is answered as usual, so that what is queued after it waits for the one after.</summary>
    public void KnowsNext() =>
        _next.Enqueue(_ => Task.FromResult<Result<VideoDetails>>(Details("How Tides Really Work")));

    /// <summary>The next question is refused for good, as for a private video.</summary>
    public void RefusesNext(string reason) =>
        _next.Enqueue(_ => Task.FromResult<Result<VideoDetails>>(Result.Invalid(new ValidationError(reason))));

    /// <summary>The next question gets no details, for the reason given, as when YouTube cannot be reached.</summary>
    public void FailsNext(string reason) => _next.Enqueue(_ => Task.FromResult<Result<VideoDetails>>(Result.Error(reason)));

    /// <summary>The next question is answered when the test says so.</summary>
    public TaskCompletionSource<Result<VideoDetails>> HoldsNext()
    {
        var held = new TaskCompletionSource<Result<VideoDetails>>(TaskCreationOptions.RunContinuationsAsynchronously);
        _next.Enqueue(cancellationToken => held.Task.WaitAsync(cancellationToken));
        return held;
    }

    public Task<Result<VideoDetails>> FetchDetailsAsync(ProviderVideoId providerVideoId, CancellationToken cancellationToken)
    {
        _asked.Enqueue(providerVideoId.Value);
        return _next.TryDequeue(out var answer)
            ? answer(cancellationToken)
            : Task.FromResult<Result<VideoDetails>>(_otherwise(providerVideoId));
    }
}
