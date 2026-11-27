using System.Collections.Concurrent;
using Ardalis.Result;
using Videomatic.Application.Videos;
using Videomatic.Domain.Videos.ValueObjects;

namespace Videomatic.Tests.Support;

/// <summary>
/// Stands in for YouTube. Unless told otherwise it knows every video, each with a title naming its ID.
/// A test can queue up answers, which are given one at a time before that.
/// </summary>
public sealed class FakeProvider : IVideoDetailsFetcher
{
    private readonly ConcurrentQueue<Func<CancellationToken, Task<Result<VideoDetails>>>> _next = new();
    private readonly ConcurrentQueue<string> _asked = new();
    private Func<ProviderVideoId, Result<VideoDetails>> _otherwise =
        id => Details($"Video {id.Value}");

    /// <summary>The YouTube IDs asked about, in order.</summary>
    public IReadOnlyList<string> Asked => [.. _asked];

    public static VideoDetails Details(string title) =>
        new(title, "Kitchen Table Science", new DateOnly(2026, 10, 14), TimeSpan.FromSeconds(724));

    /// <summary>What every video is from now on.</summary>
    public void Answers(VideoDetails details) => _otherwise = _ => details;

    public void AnswersNext(Result<VideoDetails> answer) => _next.Enqueue(_ => Task.FromResult(answer));

    public void AnswersNext(Func<CancellationToken, Task<Result<VideoDetails>>> answer) => _next.Enqueue(answer);

    /// <summary>As YouTube refuses a video for good, such as a private one.</summary>
    public void RefusesNext(string reason) => AnswersNext(Result.Invalid(new ValidationError(reason)));

    /// <summary>As trouble that may pass, such as a lost connection.</summary>
    public void FailsNext(string reason) => AnswersNext(Result.Error(reason));

    /// <summary>The next question gets no answer until the app gives up on it.</summary>
    public void HangsNext() => AnswersNext(async cancellationToken =>
    {
        await Task.Delay(Timeout.Infinite, cancellationToken);
        throw new InvalidOperationException("Never reached.");
    });

    /// <summary>The next question is answered when the test says so.</summary>
    public TaskCompletionSource<Result<VideoDetails>> HoldsNext()
    {
        var held = new TaskCompletionSource<Result<VideoDetails>>(TaskCreationOptions.RunContinuationsAsynchronously);
        AnswersNext(cancellationToken => held.Task.WaitAsync(cancellationToken));
        return held;
    }

    public Task<Result<VideoDetails>> Fetch(
        ProviderVideoId providerVideoId, string address, CancellationToken cancellationToken)
    {
        _asked.Enqueue(providerVideoId.Value);
        return _next.TryDequeue(out var answer)
            ? answer(cancellationToken)
            : Task.FromResult(_otherwise(providerVideoId));
    }
}
