using Videomatic.Domain.Videos.Events;
using Videomatic.SharedKernel.Events;

namespace Videomatic.Tests.Support;

/// <summary>A handler that cannot do its work, whichever Video it is told of.</summary>
public sealed class FailingHandler : IDomainEventHandler<VideoDeletingEvent>
{
    public const string Reason = "The handler cannot do its work.";

    public Task Handle(VideoDeletingEvent domainEvent, CancellationToken cancellationToken) =>
        throw new InvalidOperationException(Reason);
}
