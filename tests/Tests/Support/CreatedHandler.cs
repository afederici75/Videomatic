using Videomatic.Domain.Videos.Enumerations;
using Videomatic.Domain.Videos.ValueObjects;
using Microsoft.Extensions.Logging;
using Videomatic.Application;
using Videomatic.Domain.Videos.Events;
using Videomatic.SharedKernel.Events;

namespace Videomatic.Tests.Support;

/// <summary>A handler that does what a handler of a created Video does for the tests that watch one: it tags its span and logs.</summary>
public sealed partial class CreatedHandler(ILogger<CreatedHandler> logger) : IDomainEventHandler<VideoCreatedEvent>
{
    public Task Handle(VideoCreatedEvent domainEvent, CancellationToken cancellationToken)
    {
        System.Diagnostics.Activity.Current.TagVideo(domainEvent.VideoId, domainEvent.ProviderVideoId);
        Created(logger, domainEvent.VideoId, domainEvent.ProviderVideoId.Provider, domainEvent.ProviderVideoId.Value);
        return Task.CompletedTask;
    }

    [LoggerMessage(LogLevel.Information, "Video {VideoId} ({Provider} {ProviderVideoId}) was created")]
    private static partial void Created(ILogger logger, VideoId videoId, Provider provider, string providerVideoId);
}
