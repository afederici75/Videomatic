namespace Videomatic.SharedKernel.Messaging;

/// <summary>A request to read something without changing it.</summary>
public interface IQuery<out TResponse> : Mediator.IQuery<TResponse>;
