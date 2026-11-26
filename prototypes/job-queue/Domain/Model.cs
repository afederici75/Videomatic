// PROTOTYPE: throwaway. One file on purpose. Only package: Mediator.Abstractions.
namespace Proto.Domain;

public readonly record struct VideoId(Guid Value) { public override string ToString() => Value.ToString("N")[..8]; }
public readonly record struct JobId(Guid Value) { public override string ToString() => Value.ToString("N")[..8]; }

public interface IDomainEvent : Mediator.INotification;
public sealed record VideoSubmitted(VideoId VideoId) : IDomainEvent;
public sealed record VideoDetailsFetched(VideoId VideoId) : IDomainEvent;
public sealed record AudioDownloaded(VideoId VideoId) : IDomainEvent;
public sealed record VideoTranscribed(VideoId VideoId) : IDomainEvent;
public sealed record VideoRetried(VideoId VideoId) : IDomainEvent;
public sealed record JobGaveUp(JobId JobId, VideoId VideoId) : IDomainEvent;

public abstract class Entity
{
    private readonly List<IDomainEvent> _events = [];
    public IReadOnlyList<IDomainEvent> Events => _events;
    protected void Raise(IDomainEvent e) => _events.Add(e);
    public void ClearEvents() => _events.Clear();
}

public enum VideoState { Importing, Ready, Failed }

public sealed class Video : Entity
{
    private Video() { }

    public VideoId Id { get; private set; }
    public string ProviderId { get; private set; } = "";
    public VideoState State { get; private set; }
    public bool HasDetails { get; private set; }
    public bool HasAudio { get; private set; }

    // Knobs for the fake work.
    public int DownloadSeconds { get; private set; }
    public int TranscribeSeconds { get; private set; }
    public int FailFirst { get; private set; }
    public bool Permanent { get; private set; }
    public bool Blocking { get; private set; }

    public static Video Submit(string providerId, int download, int transcribe, int failFirst, bool permanent, bool blocking)
    {
        var v = new Video
        {
            Id = new(Guid.CreateVersion7()), ProviderId = providerId, DownloadSeconds = download,
            TranscribeSeconds = transcribe, FailFirst = failFirst, Permanent = permanent, Blocking = blocking,
        };
        v.Raise(new VideoSubmitted(v.Id));
        return v;
    }

    public void RecordDetails()
    {
        if (State != VideoState.Importing || HasDetails) return;
        HasDetails = true;
        Raise(new VideoDetailsFetched(Id));
    }

    public void RecordAudio()
    {
        if (State != VideoState.Importing || HasAudio) return;
        HasAudio = true;
        Raise(new AudioDownloaded(Id));
    }

    public void RecordTranscript()
    {
        if (State != VideoState.Importing) return;
        State = VideoState.Ready;
        Raise(new VideoTranscribed(Id));
    }

    public void MarkFailed() { if (State == VideoState.Importing) State = VideoState.Failed; }

    public void Retry()
    {
        if (State != VideoState.Failed) return;
        State = VideoState.Importing;
        Raise(new VideoRetried(Id));
    }
}

public enum Lane { Details, Download, Transcription }
public enum JobState { Waiting, Running, Succeeded, Failed }

public sealed class Job : Entity
{
    public const int MaxAttempts = 3;
    private Job() { }

    public JobId Id { get; private set; }
    public VideoId VideoId { get; private set; }
    public string Command { get; private set; } = "";
    public string Data { get; private set; } = "";
    public Lane Lane { get; private set; }
    public JobState State { get; private set; }
    public int Attempts { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset NotBefore { get; private set; }
    public Guid? LeaseToken { get; private set; }
    public DateTimeOffset? LeaseUntil { get; private set; }
    public string? LastError { get; private set; }
    public string? TraceParent { get; private set; }
    public string? EarlierTraceParent { get; private set; }

    public static Job Queue(VideoId video, string command, string data, Lane lane, string? trace, DateTimeOffset now) => new()
    {
        Id = new(Guid.CreateVersion7()), VideoId = video, Command = command, Data = data, Lane = lane,
        CreatedAt = now, NotBefore = now, TraceParent = trace,
    };

    public void Claim(DateTimeOffset now, TimeSpan lease)
    {
        State = JobState.Running;
        Attempts++;
        LeaseToken = Guid.NewGuid();
        LeaseUntil = now + lease;
    }

    public void Succeed() { State = JobState.Succeeded; DropLease(); }

    public void FailAttempt(string error, bool permanent, DateTimeOffset now, TimeSpan baseDelay)
    {
        LastError = error;
        DropLease();
        if (permanent || Attempts >= MaxAttempts) { GiveUp(); return; }
        State = JobState.Waiting;
        NotBefore = now + baseDelay * Math.Pow(3, Attempts - 1);
    }

    /// Normal shutdown: the attempt does not count.
    public void Release() { State = JobState.Waiting; Attempts--; DropLease(); }

    /// The last attempt crashed, so nothing else will ever fail this job.
    public void Abandon() { LastError = "lease expired on the last attempt"; DropLease(); GiveUp(); }

    public void Retry(string? trace, DateTimeOffset now)
    {
        if (State != JobState.Failed) return;
        State = JobState.Waiting;
        Attempts = 0;
        NotBefore = now;
        EarlierTraceParent = TraceParent;
        TraceParent = trace;
    }

    private void GiveUp() { State = JobState.Failed; Raise(new JobGaveUp(Id, VideoId)); }
    private void DropLease() { LeaseToken = null; LeaseUntil = null; }
}
