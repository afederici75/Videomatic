namespace Videomatic.Domain.Videos.ValueObjects;

/// <summary>How far a Job has got, in percent, and what it is doing or why it waits.</summary>
public sealed record JobProgress
{
    public const int Nothing = 0;
    public const int Everything = 100;

    public JobProgress(int percent, string message)
    {
        if (percent is < Nothing or > Everything)
        {
            throw new DomainException("The progress given is not a percentage from 0 to 100.");
        }

        if (message is null)
        {
            throw new DomainException("A progress cannot be created without a message, and none was given.");
        }

        Percent = percent;
        Message = message.Trim();
    }

    public int Percent { get; }

    public string Message { get; }
}
