namespace Videomatic.SharedKernel.Messaging;

internal sealed class MediatorSender(Mediator.ISender sender) : ISender
{
    private readonly Mediator.ISender _sender = sender;

    public ValueTask<TResponse> Send<TResponse>(ICommand<TResponse> command, CancellationToken cancellationToken) =>
        _sender.Send(command, cancellationToken);

    public ValueTask<TResponse> Send<TResponse>(IQuery<TResponse> query, CancellationToken cancellationToken) =>
        _sender.Send(query, cancellationToken);
}
