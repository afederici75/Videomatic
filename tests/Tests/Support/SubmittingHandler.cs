using Videomatic.Domain.Videos;
using Videomatic.Domain.Videos.Enumerations;
using Videomatic.Domain.Videos.Events;
using Videomatic.Domain.Videos.ValueObjects;
using Videomatic.SharedKernel.CQRS;
using Videomatic.SharedKernel.Events;

namespace Videomatic.Tests.Support;

/// <summary>
/// A handler that saves something, which none of the app's does yet: told of a claimed Job, it adds a
/// second Video. It does not look whether it already has, so doing its work twice would show.
/// </summary>
public sealed class SubmittingHandler(IRepository<Video> videos, TimeProvider timeProvider)
    : IDomainEventHandler<JobClaimedEvent>
{
    private readonly IRepository<Video> _videos = videos ?? throw new ArgumentNullException(nameof(videos));
    private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

    public static ProviderVideoId Added { get; } = new(Provider.YouTube, "dQw4w9WgXcQ");

    public Task Handle(JobClaimedEvent domainEvent, CancellationToken cancellationToken) =>
        _videos.AddAsync(Video.Create(Added, _timeProvider), cancellationToken);
}
