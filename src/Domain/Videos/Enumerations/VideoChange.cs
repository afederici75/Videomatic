namespace Videomatic.Domain.Videos.Enumerations;

/// <summary>What can happen to a Video that exists, each named for the method that does it.</summary>
public enum VideoChange
{
    Submitted = 1,
    DetailsFetched = 2,
    AudioDownloaded = 3,
    Transcribed = 4,
    Failed = 5,
    Deleting = 6,
    Deleted = 7,
}
