namespace Videomatic.SharedKernel.Behaviors.Tracing;

/// <summary>One span for each command, so that no handler starts its own. Queries leave no trace.</summary>
public sealed class TracingBehavior<TRequest, TResponse>(TracingBehaviorOptions options)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : ICommand<TResponse>
{
    private const string OutcomeTag = "outcome";

    private readonly TracingBehaviorOptions _options = options;

    public async Task<TResponse> Handle(
        TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        using var span = _options.Source.StartActivity(typeof(TRequest).Name);
        try
        {
            var response = await next(cancellationToken);
            if (response is Ardalis.Result.IResult result)
            {
                span?.SetTag(OutcomeTag, result.Status.ToString());
                // A command returns most of its failures, which would otherwise look like success.
                if (!result.IsSuccessful())
                {
                    span?.SetStatus(ActivityStatusCode.Error, result.Status.ToString());
                }
            }

            foreach (var (name, value) in response.Ids())
            {
                span?.SetTag(name, value);
            }

            return response;
        }
        catch (Exception exception) when (!exception.IsStoppingFor(cancellationToken))
        {
            span.MarkFailed(exception);
            throw;
        }
    }
}
