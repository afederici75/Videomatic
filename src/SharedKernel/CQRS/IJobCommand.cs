namespace Videomatic.SharedKernel.CQRS;

/// <summary>
/// A command the worker sends to do one Job's work. Its handler changes aggregates and leaves them to
/// be saved with the Job once the work is done, saving earlier only what must be recorded before
/// something is made elsewhere. Its result says how the Job goes on.
/// </summary>
public interface IJobCommand : ICommand<Ardalis.Result.Result>;
