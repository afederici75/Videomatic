namespace Videomatic.SharedKernel.Messaging;

/// <summary>Hands a command or query to its handler.</summary>
public interface ISender
{
    ValueTask<TResponse> Send<TResponse>(ICommand<TResponse> command, CancellationToken cancellationToken);

    ValueTask<TResponse> Send<TResponse>(IQuery<TResponse> query, CancellationToken cancellationToken);
}
