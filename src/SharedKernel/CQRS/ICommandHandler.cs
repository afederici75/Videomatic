namespace Videomatic.SharedKernel.CQRS;

/// <summary>Carries out one kind of command.</summary>
public interface ICommandHandler<in TCommand, TResponse> : IRequestHandler<TCommand, TResponse>
    where TCommand : ICommand<TResponse>;
