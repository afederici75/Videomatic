using System.Transactions;

namespace Videomatic.SharedKernel.Behaviors.UnitOfWork;

/// <summary>
/// One transaction for each command, kept only if the command succeeds, so that no handler commits
/// or undoes anything. A Job's command is left out: its slow work must hold no transaction open, and
/// the worker saves what it changed together with the Job.
/// </summary>
public sealed class UnitOfWorkBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : ICommand<TResponse>
{
    public async Task<TResponse> Handle(
        TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (request is IJobCommand)
        {
            return await next(cancellationToken);
        }

        using var transaction = new TransactionScope(
            TransactionScopeOption.Required,
            new TransactionOptions { IsolationLevel = IsolationLevel.ReadCommitted },
            TransactionScopeAsyncFlowOption.Enabled);
        var response = await next(cancellationToken);
        if (response is not Ardalis.Result.IResult result || result.IsSuccessful())
        {
            transaction.Complete();
        }

        return response;
    }
}
