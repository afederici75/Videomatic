namespace Videomatic.SharedKernel.Events;

/// <summary>Keeps raised events until they are published.</summary>
public interface IDomainEventWriter
{
    Task WriteAsync(IEnumerable<IDomainEvent> events, CancellationToken cancellationToken);
}
