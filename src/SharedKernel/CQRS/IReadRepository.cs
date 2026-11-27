namespace Videomatic.SharedKernel.CQRS;

/// <summary>Where one kind of aggregate is read, by those that change nothing.</summary>
public interface IReadRepository<T> : IReadRepositoryBase<T>
    where T : class, IAggregateRoot;
