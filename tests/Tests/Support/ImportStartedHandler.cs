using Videomatic.Domain.Videos.Enumerations;
using Videomatic.Domain.Videos.ValueObjects;
using Microsoft.Extensions.Logging;
using Videomatic.Application;
using Videomatic.Domain.Videos.Events;
using Videomatic.SharedKernel.Events;

namespace Videomatic.Tests.Support;

/// <summary>A handler that does what a handler of a starting Import does for the tests that watch one: it tags its span and logs.</summary>
public sealed partial class ImportStartedHandler(ILogger<ImportStartedHandler> logger) : IDomainEventHandler<VideoImportStartedEvent>
{
    public Task Handle(VideoImportStartedEvent domainEvent, CancellationToken cancellationToken)
    {
        System.Diagnostics.Activity.Current.TagVideo(domainEvent.VideoId, domainEvent.ProviderVideoId);
        Started(logger, domainEvent.VideoId, domainEvent.ProviderVideoId.Provider, domainEvent.ProviderVideoId.Value);
        return Task.CompletedTask;
    }

    [LoggerMessage(LogLevel.Information, "The Import of Video {VideoId} ({Provider} {ProviderVideoId}) started")]
    private static partial void Started(ILogger logger, VideoId videoId, Provider provider, string providerVideoId);
}
