namespace Videomatic.SharedKernel.CQRS;

internal sealed class Sender(MediatR.ISender sender) : ISender
{
    private readonly MediatR.ISender _sender = sender ?? throw new ArgumentNullException(nameof(sender));

    public Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken) =>
        _sender.Send(request, cancellationToken);
}
