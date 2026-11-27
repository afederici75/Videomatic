namespace Videomatic.Domain.Videos;

/// <summary>An online video this Install has been asked to keep, from the moment its address is submitted.</summary>
public sealed class Video
{
    private Video(ProviderVideoId providerVideoId, string address, VideoState state)
    {
        ProviderVideoId = providerVideoId;
        Address = address;
        State = state;
    }

    // For loading from the database.
    private Video()
    {
        ProviderVideoId = null!;
        Address = null!;
    }

    public VideoId Id { get; private set; }

    public ProviderVideoId ProviderVideoId { get; private set; }

    /// <summary>The one address kept for the Video, whichever link style was submitted.</summary>
    public string Address { get; private set; }

    public VideoState State { get; private set; }

    public static Video Create(ProviderVideoId providerVideoId, string address) =>
        new(providerVideoId, address, VideoState.Importing);
}
