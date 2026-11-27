namespace Videomatic.Domain.Videos.Enumerations;

public enum VideoState
{
    /// <summary>The Video's Import is still under way.</summary>
    Importing = 1,

    /// <summary>The Import stopped on its own because a Job gave up.</summary>
    Failed = 2,
}
