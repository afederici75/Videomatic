namespace Videomatic.SharedKernel.Events;

/// <summary>An event handler could not finish yet, so the event is to be delivered again.</summary>
public sealed class EventPostponedException(Ardalis.Result.IResult result)
    : Exception(result.RefusalMessage())
{
    public ResultStatus Outcome { get; } = result.Status;
}
