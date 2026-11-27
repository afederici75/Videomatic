namespace Videomatic.SharedKernel.CQRS;

/// <summary>Answers one kind of query.</summary>
public interface IQueryHandler<in TQuery, TResponse> : IRequestHandler<TQuery, TResponse>
    where TQuery : IQuery<TResponse>;
