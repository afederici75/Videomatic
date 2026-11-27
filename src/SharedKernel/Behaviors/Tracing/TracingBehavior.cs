namespace Videomatic.SharedKernel.Behaviors.Tracing;

/// <summary>One span for each command, so that no handler starts its own. Queries leave no trace.</summary>
public sealed class TracingBehavior<TRequest, TResponse>(TracingBehaviorOptions options)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : ICommand<TResponse>
{
    private const string OutcomeTag = "outcome";

    private readonly TracingBehaviorOptions _options = options ?? throw new ArgumentNullException(nameof(options));

    public async Task<TResponse> Handle(
        TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        using var span = _options.Source.StartActivity(typeof(TRequest).Name);
        Tag(span, StronglyTypedIds.Of(request));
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

            Tag(span, StronglyTypedIds.Of(response));
            return response;
        }
        catch (Exception exception) when (exception.IsRefusal(out var outcome))
        {
            span?.SetTag(OutcomeTag, outcome.ToString());
            span?.SetStatus(ActivityStatusCode.Error, outcome.ToString());
            throw;
        }
        catch (Exception exception) when (!exception.IsStoppingFor(cancellationToken))
        {
            span.MarkFailed(exception);
            throw;
        }
    }

    private static void Tag(Activity? span, IEnumerable<KeyValuePair<string, object>> ids)
    {
        foreach (var (name, value) in ids)
        {
            span?.SetTag(name, value);
        }
    }
}
