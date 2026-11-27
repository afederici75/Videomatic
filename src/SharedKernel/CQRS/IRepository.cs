namespace Videomatic.SharedKernel.CQRS;

/// <summary>Where one kind of aggregate is saved and changed.</summary>
public interface IRepository<T> : IRepositoryBase<T>
    where T : class, IAggregateRoot;
