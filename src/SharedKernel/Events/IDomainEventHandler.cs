namespace Videomatic.SharedKernel.Events;

/// <summary>
/// Follows up one kind of event. It does no slow work, never sends a command, and is safe to run twice.
/// A result that is not a success leaves the event to be delivered again later.
/// </summary>
public interface IDomainEventHandler<in TEvent> : INotificationHandler<TEvent>
    where TEvent : IDomainEvent
{
    new Task<Result> Handle(TEvent domainEvent, CancellationToken cancellationToken);

    // The library's own shape returns nothing, so a refusal has to travel on as an exception.
    async Task INotificationHandler<TEvent>.Handle(TEvent notification, CancellationToken cancellationToken)
    {
        var result = await Handle(notification, cancellationToken);
        if (!result.IsSuccessful())
        {
            throw new EventPostponedException(result);
        }
    }
}
