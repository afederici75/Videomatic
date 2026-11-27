namespace Videomatic.SharedKernel.CQRS;

/// <summary>Hands a command or query to its handler.</summary>
public interface ISender
{
    Task<TResponse> Send<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken);
}
