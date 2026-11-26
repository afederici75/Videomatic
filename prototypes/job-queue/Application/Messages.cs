// PROTOTYPE: throwaway.
using Mediator;
using Microsoft.Extensions.Logging;
using Proto.Domain;

namespace Proto.Application;

public interface IVideoCommand : ICommand { VideoId VideoId { get; } }
public sealed record FetchDetails(VideoId VideoId) : IVideoCommand;
public sealed record DownloadAudio(VideoId VideoId) : IVideoCommand;
public sealed record TranscribeVideo(VideoId VideoId) : IVideoCommand;

public interface IStore
{
    ValueTask<Video> Video(VideoId id, CancellationToken ct);
    ValueTask Queue<TCommand>(TCommand command, Lane lane, CancellationToken ct) where TCommand : IVideoCommand;
    ValueTask RetryFailedJob(VideoId id, CancellationToken ct);
}

public interface IFakeWork
{
    Task Download(Video video, CancellationToken ct);
    Task Transcribe(Video video, CancellationToken ct);
    Task CreateNote(Video video);
    Task AddTranscript(Video video);
}

public sealed class QueueFetchDetails(IStore store) : INotificationHandler<VideoSubmitted>
{
    public ValueTask Handle(VideoSubmitted n, CancellationToken ct) =>
        store.Queue(new FetchDetails(n.VideoId), Lane.Details, ct);
}

public sealed class QueueDownload(IStore store) : INotificationHandler<VideoDetailsFetched>
{
    public ValueTask Handle(VideoDetailsFetched n, CancellationToken ct) =>
        store.Queue(new DownloadAudio(n.VideoId), Lane.Download, ct);
}

public sealed class QueueTranscription(IStore store) : INotificationHandler<AudioDownloaded>
{
    public ValueTask Handle(AudioDownloaded n, CancellationToken ct) =>
        store.Queue(new TranscribeVideo(n.VideoId), Lane.Transcription, ct);
}

public sealed class MarkVideoFailed(IStore store) : INotificationHandler<JobGaveUp>
{
    public async ValueTask Handle(JobGaveUp n, CancellationToken ct) =>
        (await store.Video(n.VideoId, ct)).MarkFailed();
}

public sealed class RestartFailedJob(IStore store) : INotificationHandler<VideoRetried>
{
    public ValueTask Handle(VideoRetried n, CancellationToken ct) =>
        store.RetryFailedJob(n.VideoId, ct);
}

public sealed class FetchDetailsHandler(IStore store, IFakeWork work) : ICommandHandler<FetchDetails>
{
    public async ValueTask<Unit> Handle(FetchDetails c, CancellationToken ct)
    {
        var video = await store.Video(c.VideoId, ct);
        await work.CreateNote(video);
        video.RecordDetails();
        return Unit.Value;
    }
}

public sealed class DownloadAudioHandler(IStore store, IFakeWork work) : ICommandHandler<DownloadAudio>
{
    public async ValueTask<Unit> Handle(DownloadAudio c, CancellationToken ct)
    {
        var video = await store.Video(c.VideoId, ct);
        await work.Download(video, ct);
        video.RecordAudio();
        return Unit.Value;
    }
}

public sealed class TranscribeVideoHandler(IStore store, IFakeWork work) : ICommandHandler<TranscribeVideo>
{
    public async ValueTask<Unit> Handle(TranscribeVideo c, CancellationToken ct)
    {
        var video = await store.Video(c.VideoId, ct);
        await work.Transcribe(video, ct);
        await work.AddTranscript(video);
        video.RecordTranscript();
        return Unit.Value;
    }
}

public sealed class LoggingBehavior<TMessage, TResponse>(ILogger<LoggingBehavior<TMessage, TResponse>> log)
    : IPipelineBehavior<TMessage, TResponse> where TMessage : IMessage
{
    public async ValueTask<TResponse> Handle(TMessage message, MessageHandlerDelegate<TMessage, TResponse> next, CancellationToken ct)
    {
        log.LogInformation("BEHAVIOR wraps {Message}", typeof(TMessage).Name);
        return await next(message, ct);
    }
}
