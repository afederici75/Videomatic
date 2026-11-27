namespace Videomatic.SharedKernel;

public static class CancellationExtensions
{
    /// <summary>
    /// Whether an exception is only the answer to being asked to stop, as at shutdown, and so not a
    /// failure. Anything else that goes wrong while stopping still is one.
    /// </summary>
    public static bool IsStoppingFor(this Exception exception, CancellationToken cancellationToken) =>
        exception is OperationCanceledException && cancellationToken.IsCancellationRequested;
}
