namespace Videomatic.SharedKernel.Events;

/// <summary>An event raised before its aggregate's first save, so before there is an ID to carry.</summary>
public interface IRehydratableDomainEvent<in TAggregate>
    where TAggregate : IAggregateRoot
{
    /// <summary>The event again, with what the database set when the aggregate was inserted.</summary>
    IDomainEvent RehydrateFromEntity(TAggregate aggregate);
}
