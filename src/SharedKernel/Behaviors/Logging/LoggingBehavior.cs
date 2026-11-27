namespace Videomatic.SharedKernel.Behaviors.Logging;

/// <summary>Logs each request by name and outcome, never by its contents.</summary>
public sealed class LoggingBehavior<TRequest, TResponse>(ILogger<LoggingBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly ILogger<LoggingBehavior<TRequest, TResponse>> _logger = logger;

    public async Task<TResponse> Handle(
        TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var name = typeof(TRequest).Name;
        // Queries are asked once a second while progress is watched.
        var level = request is IBaseQuery ? LogLevel.Debug : LogLevel.Information;
        _logger.LogStarted(level, name);
        try
        {
            var response = await next(cancellationToken);
            using var ids = _logger.BeginScope(response.Ids());
            if (response is Ardalis.Result.IResult result)
            {
                _logger.LogFinished(result.IsSuccessful() ? level : LogLevel.Warning, name, result.Status);
            }
            else
            {
                _logger.LogFinished(level, name, ResultStatus.Ok);
            }

            return response;
        }
        // Stopping on request, as at shutdown, is not an error.
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogCrashed(exception, name);
            throw;
        }
    }
}
