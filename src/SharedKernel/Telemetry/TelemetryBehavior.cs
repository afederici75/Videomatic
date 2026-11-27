using Mediator;

namespace Videomatic.SharedKernel.Telemetry;

/// <summary>Records every command on its way to its handler.</summary>
public sealed class TelemetryBehavior<TMessage, TResponse>(OperationRecorder recorder)
    : IPipelineBehavior<TMessage, TResponse>
    where TMessage : Messaging.ICommand<TResponse>
{
    private readonly OperationRecorder _recorder = recorder;

    public ValueTask<TResponse> Handle(
        TMessage message,
        MessageHandlerDelegate<TMessage, TResponse> next,
        CancellationToken cancellationToken) =>
        _recorder.Record(typeof(TMessage).Name, message, token => next(message, token), cancellationToken);
}
