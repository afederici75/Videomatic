namespace Videomatic.Domain.Videos.Enumerations;

/// <summary>Where a Video stands. While it is imported, the state says how far that has got.</summary>
public enum VideoState
{
    /// <summary>The Import has not yet fetched the details.</summary>
    Submitted = 1,

    /// <summary>The details are in the Video note, and the audio is not yet downloaded.</summary>
    DetailsFetched = 2,

    /// <summary>The audio is downloaded and not yet transcribed.</summary>
    AudioDownloaded = 3,

    /// <summary>The Transcript is in the Video note.</summary>
    Ready = 4,

    /// <summary>The Import stopped on its own because a Job gave up.</summary>
    Failed = 5,

    /// <summary>The Delete is still under way.</summary>
    Deleting = 6,

    /// <summary>The Delete has finished. Only that fact is remembered.</summary>
    Deleted = 7,
}
