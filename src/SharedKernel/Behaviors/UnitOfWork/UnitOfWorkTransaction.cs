using System.Transactions;

namespace Videomatic.SharedKernel.Behaviors.UnitOfWork;

/// <summary>The one kind of transaction that keeps several saves together.</summary>
public static class UnitOfWorkTransaction
{
    /// <summary>Joins the transaction around the call, or starts one. Kept only if completed.</summary>
    public static TransactionScope Begin() => new(
        TransactionScopeOption.Required,
        new TransactionOptions { IsolationLevel = IsolationLevel.ReadCommitted },
        TransactionScopeAsyncFlowOption.Enabled);
}
