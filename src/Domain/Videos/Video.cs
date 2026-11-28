using System.Diagnostics;

namespace Videomatic.Domain.Videos;

/// <summary>An online video this Install has been asked to keep, from the moment its address is submitted.</summary>
[DebuggerDisplay("{ProviderVideoId.Value,nq} {State}")]
public sealed class Video : Entity<VideoId>, IAggregateRoot
{
    public ProviderVideoId ProviderVideoId { get; private set; } = null!;

    public VideoState State { get; private set; }

    /// <exception cref="DomainException">The Provider's ID is missing.</exception>
    public static Video Create(ProviderVideoId providerVideoId)
    {
        if (providerVideoId is null)
        {
            throw new DomainException("A Video needs its Provider's ID.");
        }

        return new Video
        {
            ProviderVideoId = providerVideoId,
            State = VideoState.Submitted,
        };
    }

    // Required by Entity Framework.
    private Video()
    {
    }
}
