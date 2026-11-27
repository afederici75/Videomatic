namespace Videomatic.SharedKernel.Behaviors.Tracing;

/// <summary>One span for each command, so that no handler starts its own. Queries leave no trace.</summary>
public sealed class TracingBehavior<TRequest, TResponse>(TracingBehaviorOptions options)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : ICommand<TResponse>
{
    private readonly TracingBehaviorOptions _options = options;

    public async Task<TResponse> Handle(
        TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        using var span = _options.Source.StartActivity(typeof(TRequest).Name);
        try
        {
            var response = await next(cancellationToken);
            // A command reports most of its failures by returning them, which would otherwise look like success.
            if (response is Ardalis.Result.IResult result && !result.IsSuccessful())
            {
                span?.SetStatus(ActivityStatusCode.Error, result.Status.ToString());
            }

            foreach (var (name, value) in response.Ids())
            {
                span?.SetTag(name, value);
            }

            return response;
        }
        // Stopping on request, as at shutdown, is not an error.
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            span?.SetStatus(ActivityStatusCode.Error);
            span?.AddException(exception);
            throw;
        }
    }
}
