using System.Diagnostics;

namespace Videomatic.Domain.Videos;

/// <summary>An online video this Install has been asked to keep, from the moment its address is submitted.</summary>
[DebuggerDisplay("{ProviderVideoId.Value,nq} {State}")]
public sealed class Video : Entity<VideoId>, IAggregateRoot
{
    // Every change: the states it is allowed from, and the state it leads to.
    private static readonly Dictionary<VideoChange, (VideoState[] From, VideoState To)> Changes = new()
    {
        [VideoChange.Submitted] = (
            [
                VideoState.Submitted,
                VideoState.DetailsFetched,
                VideoState.AudioDownloaded,
                VideoState.Ready,
                VideoState.Failed,
                VideoState.Deleted,
            ],
            VideoState.Submitted),
        [VideoChange.DetailsFetched] = ([VideoState.Submitted], VideoState.DetailsFetched),
        [VideoChange.AudioDownloaded] = ([VideoState.DetailsFetched], VideoState.AudioDownloaded),
        [VideoChange.Transcribed] = ([VideoState.AudioDownloaded], VideoState.Ready),
        [VideoChange.Failed] = (
            [VideoState.Submitted, VideoState.DetailsFetched, VideoState.AudioDownloaded],
            VideoState.Failed),
        [VideoChange.Deleting] = (
            [
                VideoState.Submitted,
                VideoState.DetailsFetched,
                VideoState.AudioDownloaded,
                VideoState.Ready,
                VideoState.Failed,
            ],
            VideoState.Deleting),
        [VideoChange.Deleted] = ([VideoState.Deleting], VideoState.Deleted),
    };

    public ProviderVideoId ProviderVideoId { get; private set; } = null!;

    public VideoState State { get; private set; }

    /// <summary>Where the Video note is, once the Video has one to lose.</summary>
    public NoteLocation? NoteLocation { get; private set; }

    /// <summary>Why the Import failed.</summary>
    public string? FailureReason { get; private set; }

    /// <exception cref="DomainException">The Provider's ID is missing.</exception>
    public static Video Create(ProviderVideoId providerVideoId)
    {
        if (providerVideoId is null)
        {
            throw new DomainException("A Video needs its Provider's ID.");
        }

        var video = new Video
        {
            ProviderVideoId = providerVideoId,
            State = VideoState.Submitted,
        };
        video.RegisterDomainEvent(new VideoSubmittedEvent(video));
        return video;
    }

    /// <summary>Whether the Video's state allows the change.</summary>
    public bool Can(VideoChange change) => Changes[change].From.Contains(State);

    /// <summary>The person submitted the video again, so its Import starts from the beginning.</summary>
    /// <exception cref="DomainException">The Video is Deleting.</exception>
    public void Submitted()
    {
        ChangeState(VideoChange.Submitted);
        NoteLocation = null;
        FailureReason = null;
        RegisterDomainEvent(new VideoSubmittedEvent(this));
    }

    /// <summary>The details are in the Video note.</summary>
    /// <exception cref="DomainException">The location is missing, or the Video is not Submitted.</exception>
    public void DetailsFetched(NoteLocation noteLocation)
    {
        if (noteLocation is null)
        {
            throw new DomainException("A Video's details are kept in its note.");
        }

        ChangeState(VideoChange.DetailsFetched);
        NoteLocation = noteLocation;
        RegisterDomainEvent(new VideoDetailsFetchedEvent(Id));
    }

    /// <summary>The audio is on disk.</summary>
    /// <exception cref="DomainException">The details have not just been fetched.</exception>
    public void AudioDownloaded()
    {
        ChangeState(VideoChange.AudioDownloaded);
        RegisterDomainEvent(new AudioDownloadedEvent(Id));
    }

    /// <summary>The Transcript is in the Video note, which finishes the Import.</summary>
    /// <exception cref="DomainException">The audio has not just been downloaded.</exception>
    public void Transcribed()
    {
        ChangeState(VideoChange.Transcribed);
        RegisterDomainEvent(new VideoTranscribedEvent(Id));
    }

    /// <summary>The Import has stopped on its own.</summary>
    /// <exception cref="DomainException">There is no reason, or no Import is under way.</exception>
    public void Failed(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new DomainException("A Failed Video needs a reason.");
        }

        ChangeState(VideoChange.Failed);
        FailureReason = reason;
        NoteLocation = null;
        RegisterDomainEvent(new VideoFailedEvent(Id));
    }

    /// <summary>A Delete is under way. The note location stays, as the Delete has the note to remove.</summary>
    /// <exception cref="DomainException">The Video is already Deleting or Deleted.</exception>
    public void Deleting()
    {
        ChangeState(VideoChange.Deleting);
        FailureReason = null;
        RegisterDomainEvent(new VideoDeletingEvent(Id));
    }

    /// <summary>The Delete has finished.</summary>
    /// <exception cref="DomainException">The Video is not Deleting.</exception>
    public void Deleted()
    {
        ChangeState(VideoChange.Deleted);
        NoteLocation = null;
        RegisterDomainEvent(new VideoDeletedEvent(Id));
    }

    private void ChangeState(VideoChange change)
    {
        if (!Can(change))
        {
            throw new DomainException($"A Video cannot go from {State} to {Changes[change].To}.");
        }

        State = Changes[change].To;
    }

    // Required by Entity Framework.
    private Video()
    {
    }
}
