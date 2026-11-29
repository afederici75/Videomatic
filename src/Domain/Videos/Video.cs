using System.Diagnostics;

namespace Videomatic.Domain.Videos;

/// <summary>An online video this Install has been asked to keep, from the moment its address is submitted.</summary>
[DebuggerDisplay("{ProviderVideoId.Value,nq} {State}")]
public sealed class Video : Entity<VideoId>, IAggregateRoot
{
    public ProviderVideoId ProviderVideoId { get; private set; } = null!;

    public VideoState State { get; private set; }

    /// <summary>Where the Video note is, once the Video has one to lose. A Deleted Video keeps where it was.</summary>
    public NoteLocation? NoteLocation { get; private set; }

    /// <summary>Why the Import failed.</summary>
    public string? FailureReason { get; private set; }

    /// <exception cref="DomainException">The Provider's ID is missing.</exception>
    public static Video Create(ProviderVideoId providerVideoId)
    {
        if (providerVideoId is null)
        {
            throw new DomainException("A Video cannot be created without the Provider's ID, and none was given.");
        }

        var video = new Video
        {
            ProviderVideoId = providerVideoId,
            State = VideoState.Submitted,
        };
        video.RegisterDomainEvent(new VideoCreatedEvent(video));
        return video;
    }

    /// <summary>The person submitted the video again, so its Import starts from the beginning.</summary>
    /// <exception cref="DomainException">The Video is Deleting.</exception>
    public void Submitted()
    {
        ChangeState(VideoState.Submitted);
        NoteLocation = null;
        FailureReason = null;
        RegisterDomainEvent(new VideoSubmittedEvent(Id));
    }

    /// <summary>The details are in the Video note.</summary>
    /// <exception cref="DomainException">The location is missing, or the Video is not Submitted.</exception>
    public void DetailsFetched(NoteLocation noteLocation)
    {
        if (noteLocation is null)
        {
            throw new DomainException("DetailsFetched requires the location of the Video note, and none was given.");
        }

        ChangeState(VideoState.DetailsFetched);
        NoteLocation = noteLocation;
        RegisterDomainEvent(new VideoDetailsFetchedEvent(Id));
    }

    /// <summary>The audio is on disk.</summary>
    /// <exception cref="DomainException">The details have not just been fetched.</exception>
    public void AudioDownloaded()
    {
        ChangeState(VideoState.AudioDownloaded);
        RegisterDomainEvent(new AudioDownloadedEvent(Id));
    }

    /// <summary>The Transcript is in the Video note, which finishes the Import.</summary>
    /// <exception cref="DomainException">The audio has not just been downloaded.</exception>
    public void Transcribed()
    {
        ChangeState(VideoState.Ready);
        RegisterDomainEvent(new VideoTranscribedEvent(Id));
    }

    /// <summary>The Import has stopped on its own.</summary>
    /// <exception cref="DomainException">There is no reason, or no Import is under way.</exception>
    public void Failed(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new DomainException("Failed requires a reason, and the one given is null or blank.");
        }

        ChangeState(VideoState.Failed);
        FailureReason = reason;
        NoteLocation = null;
        RegisterDomainEvent(new VideoFailedEvent(Id));
    }

    /// <summary>A Delete is under way. The note location stays, as the Delete has the note to remove.</summary>
    /// <exception cref="DomainException">The Video is already Deleting or Deleted.</exception>
    public void Deleting()
    {
        ChangeState(VideoState.Deleting);
        FailureReason = null;
        RegisterDomainEvent(new VideoDeletingEvent(Id));
    }

    /// <summary>The Delete has finished.</summary>
    /// <exception cref="DomainException">The Video is not Deleting.</exception>
    public void Deleted()
    {
        ChangeState(VideoState.Deleted);
        RegisterDomainEvent(new VideoDeletedEvent(this));
    }

    // Each state, and the states it can be entered from. Only ChangeState reads it.
    private static readonly IReadOnlyDictionary<VideoState, IReadOnlyList<VideoState>> AllowedFrom =
        new Dictionary<VideoState, IReadOnlyList<VideoState>>
        {
            [VideoState.Submitted] =
            [
                VideoState.Submitted,
                VideoState.DetailsFetched,
                VideoState.AudioDownloaded,
                VideoState.Ready,
                VideoState.Failed,
                VideoState.Deleted,
            ],
            [VideoState.DetailsFetched] = [VideoState.Submitted],
            [VideoState.AudioDownloaded] = [VideoState.DetailsFetched],
            [VideoState.Ready] = [VideoState.AudioDownloaded],
            [VideoState.Failed] = [VideoState.Submitted, VideoState.DetailsFetched, VideoState.AudioDownloaded],
            [VideoState.Deleting] =
            [
                VideoState.Submitted,
                VideoState.DetailsFetched,
                VideoState.AudioDownloaded,
                VideoState.Ready,
                VideoState.Failed,
            ],
            [VideoState.Deleted] = [VideoState.Deleting],
        };

    private void ChangeState(VideoState target)
    {
        if (!AllowedFrom[target].Contains(State))
        {
            throw new DomainException($"A Video cannot go from {State} to {target}.");
        }

        State = target;
    }

    // Required by Entity Framework.
    private Video()
    {
    }
}
