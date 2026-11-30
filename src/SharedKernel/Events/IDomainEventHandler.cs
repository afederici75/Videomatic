namespace Videomatic.SharedKernel.Events;

/// <summary>Reacts to one kind of domain event, after the change that raised it is saved.</summary>
public interface IDomainEventHandler<in TEvent> : INotificationHandler<TEvent>
    where TEvent : IDomainEvent;
