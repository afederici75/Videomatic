namespace Videomatic.Domain.Videos.Enumerations;

/// <summary>Where a Video stands. While it is imported, the state says how far that has got.</summary>
public enum VideoState
{
    /// <summary>The Import has not yet fetched the details.</summary>
    Submitted = 0,

    /// <summary>The details are in the Video note, and the audio is not yet downloaded.</summary>
    DetailsFetched = 1,

    /// <summary>The audio is downloaded and not yet transcribed.</summary>
    AudioDownloaded = 2,

    /// <summary>The Transcript is in the Video note.</summary>
    Ready = 3,

    /// <summary>The Import stopped on its own because a Job gave up.</summary>
    Failed = 4,

    /// <summary>The Delete is still under way.</summary>
    Deleting = 5,

    /// <summary>The Delete has finished. Only that fact is remembered.</summary>
    Deleted = 6,
}
