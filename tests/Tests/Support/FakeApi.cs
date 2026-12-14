using Videomatic.Application.Videos.Commands;
using Videomatic.Application.Videos.Queries;
using Videomatic.Cli.Generated;

namespace Videomatic.Tests.Support;

/// <summary>Stands in for the app's API, giving one queued answer each time a Video is asked for.</summary>
public sealed class FakeApi : IVideomaticApi
{
    private readonly Queue<Func<GetVideoQuery.Response>> _next = new();

    /// <summary>How many queued answers have not been asked for.</summary>
    public int Left => _next.Count;

    public void Next(GetVideoQuery.Response video, Action? then = null) => _next.Enqueue(() =>
    {
        then?.Invoke();
        return video;
    });

    public void Next(Exception failure) => _next.Enqueue(() => throw failure);

    public Task<GetVideoQuery.Response> GetVideo(int id, CancellationToken cancellationToken = default) =>
        Task.FromResult(_next.Dequeue()());

    public Task<SubmitVideoCommand.Response> SubmitVideo(
        SubmitVideoCommand body, CancellationToken cancellationToken = default) => throw new NotSupportedException();

    public Task<ListVideosQuery.Response> ListVideos(CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();
}
