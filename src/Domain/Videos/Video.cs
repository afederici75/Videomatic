namespace Videomatic.Domain.Videos;

/// <summary>An online video this Install has been asked to keep, from the moment its address is submitted.</summary>
public sealed class Video : Entity<VideoId>, IAggregateRoot
{
    private Video()
    {
    }

    public ProviderVideoId ProviderVideoId { get; private set; } = null!;

    /// <summary>The one address kept for the Video, whichever link style was submitted.</summary>
    public string Address { get; private set; } = null!;

    public VideoState State { get; private set; }

    /// <exception cref="DomainException">The Provider's ID or the address is missing.</exception>
    public static Video Create(ProviderVideoId providerVideoId, string address)
    {
        if (providerVideoId is null)
        {
            throw new DomainException("A Video needs its Provider's ID.");
        }

        if (string.IsNullOrWhiteSpace(address))
        {
            throw new DomainException("A Video needs an address.");
        }

        return new Video
        {
            ProviderVideoId = providerVideoId,
            Address = address,
            State = VideoState.Importing,
        };
    }
}
