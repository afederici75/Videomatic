// PROTOTYPE: throwaway.
using Mediator;
using Microsoft.Extensions.Logging;
using Proto.Domain;

namespace Proto.Application;

public interface IVideoCommand : ICommand { VideoId VideoId { get; } }
public sealed record FetchDetails(VideoId VideoId) : IVideoCommand;
public sealed record DownloadAudio(VideoId VideoId) : IVideoCommand;
public sealed record TranscribeVideo(VideoId VideoId) : IVideoCommand;

/// Domain events know nothing of Mediator, so each travels inside its own wrapper.
/// (A single generic wrapper does not build: Mediator has no generic notifications.)
public sealed record VideoSubmittedNotification(VideoSubmitted Event) : INotification;
public sealed record VideoDetailsFetchedNotification(VideoDetailsFetched Event) : INotification;
public sealed record AudioDownloadedNotification(AudioDownloaded Event) : INotification;
public sealed record VideoTranscribedNotification(VideoTranscribed Event) : INotification;
public sealed record VideoRetriedNotification(VideoRetried Event) : INotification;
public sealed record JobGaveUpNotification(JobGaveUp Event) : INotification;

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

public sealed class QueueFetchDetails(IStore store) : INotificationHandler<VideoSubmittedNotification>
{
    public ValueTask Handle(VideoSubmittedNotification n, CancellationToken ct) =>
        store.Queue(new FetchDetails(n.Event.VideoId), Lane.Details, ct);
}

public sealed class QueueDownload(IStore store) : INotificationHandler<VideoDetailsFetchedNotification>
{
    public ValueTask Handle(VideoDetailsFetchedNotification n, CancellationToken ct) =>
        store.Queue(new DownloadAudio(n.Event.VideoId), Lane.Download, ct);
}

public sealed class QueueTranscription(IStore store) : INotificationHandler<AudioDownloadedNotification>
{
    public ValueTask Handle(AudioDownloadedNotification n, CancellationToken ct) =>
        store.Queue(new TranscribeVideo(n.Event.VideoId), Lane.Transcription, ct);
}

public sealed class MarkVideoFailed(IStore store) : INotificationHandler<JobGaveUpNotification>
{
    public async ValueTask Handle(JobGaveUpNotification n, CancellationToken ct) =>
        (await store.Video(n.Event.VideoId, ct)).MarkFailed();
}

public sealed class RestartFailedJob(IStore store) : INotificationHandler<VideoRetriedNotification>
{
    public ValueTask Handle(VideoRetriedNotification n, CancellationToken ct) =>
        store.RetryFailedJob(n.Event.VideoId, ct);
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
