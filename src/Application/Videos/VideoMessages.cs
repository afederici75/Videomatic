namespace Videomatic.Application.Videos;

/// <summary>What the person is told about Videos.</summary>
public static class VideoMessages
{
    public const string NotAVideo = "Only YouTube addresses and IDs are accepted.";

    public const string AlreadyInLibrary = "Already in the library.";

    /// <summary>What the person is told before the Provider's own reason a video could not be added.</summary>
    public const string NotAdded = "Could not add this video:";

    public const string NotFound = "There is no such Video.";
}
