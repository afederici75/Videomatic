namespace Videomatic.SharedKernel.CQRS;

/// <summary>A request to read something without changing it.</summary>
public interface IQuery<out TResponse> : IRequest<TResponse>, IBaseQuery;
