namespace Videomatic.Domain.Videos;

/// <summary>An online video this Install has been asked to keep, from the moment its address is submitted.</summary>
public sealed class Video : Entity<VideoId>, IAggregateRoot
{
    private Video()
    {
    }

    public ProviderVideoId ProviderVideoId { get; private set; } = null!;

    /// <summary>The one address kept for the Video, whichever way it was submitted.</summary>
    public string Address { get; private set; } = null!;

    public VideoState State { get; private set; }

    /// <summary>Where the Video note is, once the Video has one to lose.</summary>
    public NoteLocation? NoteLocation { get; private set; }

    /// <summary>
    /// Whether this Import made the Video note, and so removes it if it fails. A note that was there
    /// already is kept.
    /// </summary>
    public bool NoteIsFromThisImport { get; private set; }

    /// <summary>Why the Import failed.</summary>
    public string? FailureReason { get; private set; }

    /// <exception cref="DomainException">The Provider's ID or the address is missing.</exception>
    public static Video Create(ProviderVideoId providerVideoId, string address)
    {
        if (providerVideoId is null)
        {
            throw new DomainException("A Video needs its Provider's ID.");
        }

        if (string.IsNullOrWhiteSpace(address))
        {
            throw new DomainException("A Video needs an address.");
        }

        var video = new Video
        {
            ProviderVideoId = providerVideoId,
            Address = address,
            State = VideoState.Importing,
        };
        video.Raise(new VideoSubmittedEvent(video.Id));
        return video;
    }

    /// <summary>Starts a Failed Video's Import over, because it was submitted again.</summary>
    /// <exception cref="DomainException">The Video has not failed.</exception>
    public void Submit()
    {
        if (State != VideoState.Failed)
        {
            throw new DomainException("Only a Failed Video starts over when submitted.");
        }

        StartOver();
    }

    /// <summary>Starts the Import over for a Video whose note went with the Vault folder.</summary>
    /// <exception cref="DomainException">The Video is neither Importing nor Failed.</exception>
    public void SubmitForLostNote()
    {
        if (State is not (VideoState.Importing or VideoState.Failed))
        {
            throw new DomainException("Only an Importing or Failed Video is imported again for a lost note.");
        }

        StartOver();
    }

    /// <summary>The Import is about to make the Video note, which has to be known before it exists.</summary>
    /// <exception cref="DomainException">The Video is not Importing.</exception>
    public void StartNote()
    {
        MustBeImporting();
        NoteIsFromThisImport = true;
    }

    /// <summary>The Video note could not be made, so any note found later is not this Import's.</summary>
    /// <exception cref="DomainException">The Video is not Importing.</exception>
    public void AbandonNote()
    {
        MustBeImporting();
        NoteIsFromThisImport = false;
    }

    /// <summary>The Video's details are in its note.</summary>
    /// <exception cref="DomainException">The Video is not Importing, or the location is missing.</exception>
    public void FetchDetails(NoteLocation noteLocation)
    {
        MustBeImporting();
        NoteLocation = noteLocation ?? throw new DomainException("A Video's details are kept in its note.");
    }

    /// <summary>The Import has stopped. By now any note it made is gone.</summary>
    /// <exception cref="DomainException">The Video is not Importing, or there is no reason.</exception>
    public void Fail(string reason)
    {
        MustBeImporting();
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new DomainException("A Failed Video needs a reason.");
        }

        State = VideoState.Failed;
        FailureReason = reason;
        ForgetNote();
    }

    private void StartOver()
    {
        State = VideoState.Importing;
        FailureReason = null;
        ForgetNote();
        Raise(new VideoSubmittedEvent(Id));
    }

    private void ForgetNote()
    {
        NoteLocation = null;
        NoteIsFromThisImport = false;
    }

    private void MustBeImporting()
    {
        if (State != VideoState.Importing)
        {
            throw new DomainException("The Video is not Importing.");
        }
    }
}
