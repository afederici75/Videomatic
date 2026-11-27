namespace Videomatic.SharedKernel.Messaging;

/// <summary>A request to change something. Our own name for it, so the library behind it can be replaced.</summary>
public interface ICommand<out TResponse> : Mediator.ICommand<TResponse>;
