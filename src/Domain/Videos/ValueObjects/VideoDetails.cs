namespace Videomatic.Domain.Videos.ValueObjects;

/// <summary>What the Provider says about a video: the Details a Video keeps, as they were fetched.</summary>
public sealed record VideoDetails
{
    public VideoDetails(string title, string? channel, DateOnly? uploaded, TimeSpan? duration)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new DomainException("A video's details require a title, and the one given is null or blank.");
        }

        Title = title.Trim();
        Channel = string.IsNullOrWhiteSpace(channel) ? null : channel.Trim();
        Uploaded = uploaded;
        Duration = duration;
    }

    public string Title { get; }

    public string? Channel { get; }

    public DateOnly? Uploaded { get; }

    public TimeSpan? Duration { get; }
}
