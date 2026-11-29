namespace Videomatic.Domain.Videos.Enumerations;

/// <summary>Which piece of work a Job is. Each kind is a lane of its own, running one Job at a time.</summary>
public enum JobKind
{
    Details = 0,
    Download = 1,
    Transcription = 2,
    Delete = 3,
}
