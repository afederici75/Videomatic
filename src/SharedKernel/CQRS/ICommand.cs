namespace Videomatic.SharedKernel.CQRS;

/// <summary>A request to change something.</summary>
public interface ICommand<out TResponse> : IRequest<TResponse>;
