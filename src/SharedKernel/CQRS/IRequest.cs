namespace Videomatic.SharedKernel.CQRS;

/// <summary>Anything that can be sent to a handler.</summary>
public interface IRequest<out TResponse> : MediatR.IRequest<TResponse>;
