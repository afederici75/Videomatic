namespace Videomatic.Domain.Videos.ValueObjects;

/// <summary>How far the attempt under way has got, in percent.</summary>
public sealed record JobProgress
{
    private const int Nothing = 0;
    private const int Everything = 100;

    public JobProgress(int percent)
    {
        if (percent is < Nothing or > Everything)
        {
            throw new DomainException("The progress given is not a percentage from 0 to 100.");
        }

        Percent = percent;
    }

    public int Percent { get; }
}
