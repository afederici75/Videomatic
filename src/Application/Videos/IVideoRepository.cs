using Videomatic.Domain.Videos;

namespace Videomatic.Application.Videos;

/// <summary>Where Videos are kept between runs of the app.</summary>
public interface IVideoRepository
{
    Task<Video?> Find(ProviderVideoId providerVideoId, CancellationToken cancellationToken);

    /// <summary>
    /// Saves a new Video, unless one with the same Provider's ID has been saved meanwhile.
    /// </summary>
    /// <returns>Whether this call is what saved it.</returns>
    Task<bool> TryAdd(Video video, CancellationToken cancellationToken);

    /// <summary>Every Video, oldest first.</summary>
    Task<IReadOnlyList<Video>> List(CancellationToken cancellationToken);
}
