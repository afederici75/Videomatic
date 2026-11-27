namespace Videomatic.SharedKernel.Messaging;

/// <summary>Carries out one kind of command.</summary>
public interface ICommandHandler<in TCommand, TResponse> : Mediator.ICommandHandler<TCommand, TResponse>
    where TCommand : ICommand<TResponse>;
