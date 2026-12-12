using Videomatic.SharedKernel.UserContext;

namespace Videomatic.SharedKernel.Behaviors.Tracing;

/// <summary>
/// One span for each command, so that no handler starts its own: it says who sent the command, how it ended
/// and why it was refused. Which IDs it is about, the handler adds. Queries add no span of their own.
/// </summary>
public sealed class TracingBehavior<TRequest, TResponse>(TracingBehaviorOptions options, IUserContext userContext)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : ICommand<TResponse>
{
    private const string OutcomeTag = "outcome";
    private const string UserTag = "user.name";

    private readonly TracingBehaviorOptions _options = options ?? throw new ArgumentNullException(nameof(options));
    private readonly IUserContext _userContext = userContext ?? throw new ArgumentNullException(nameof(userContext));

    public async Task<TResponse> Handle(
        TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        using var span = _options.Source.StartActivity(typeof(TRequest).Name);
        span?.SetTag(UserTag, _userContext.Name);
        try
        {
            var response = await next(cancellationToken);
            if (response is Ardalis.Result.IResult result)
            {
                span?.SetTag(OutcomeTag, result.Status.ToString());
                // A command returns most of its failures, which would otherwise look like success.
                if (!result.IsSuccessful())
                {
                    var reason = result.RefusalMessage();
                    span?.SetStatus(ActivityStatusCode.Error, reason.Length > 0 ? reason : result.Status.ToString());
                }
            }

            return response;
        }
        catch (Exception exception) when (exception.IsRefusal(out var outcome))
        {
            span?.SetTag(OutcomeTag, outcome.ToString());
            span?.SetStatus(ActivityStatusCode.Error, exception.Message);
            throw;
        }
        catch (Exception exception) when (!exception.IsStoppingFor(cancellationToken))
        {
            span.MarkFailed(exception);
            throw;
        }
    }
}
