namespace Videomatic.Domain.Videos.Enumerations;

/// <summary>Which piece of work a Job is. At most one Job of each kind runs at a time.</summary>
public enum JobKind
{
    Details = 0,
    Download = 1,
    Transcription = 2,
    Delete = 3,
}
