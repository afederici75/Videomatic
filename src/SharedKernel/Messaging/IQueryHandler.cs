namespace Videomatic.SharedKernel.Messaging;

/// <summary>Answers one kind of query.</summary>
public interface IQueryHandler<in TQuery, TResponse> : Mediator.IQueryHandler<TQuery, TResponse>
    where TQuery : IQuery<TResponse>;
