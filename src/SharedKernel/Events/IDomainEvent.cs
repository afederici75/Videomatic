namespace Videomatic.SharedKernel.Events;

/// <summary>Something an aggregate did that something else has to follow up.</summary>
public interface IDomainEvent : INotification;
