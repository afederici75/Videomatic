namespace Videomatic.SharedKernel.Events;

/// <summary>Something an aggregate did, for the rest of the app to react to.</summary>
public interface IDomainEvent : INotification;
