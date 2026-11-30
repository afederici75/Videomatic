using Videomatic.SharedKernel.UserContext;

namespace Videomatic.SharedKernel.Behaviors.Logging;

/// <summary>
/// Logs each request: its name, who sent it, the IDs it and its result carry, how it ended, how long that
/// took and why it was refused. Nothing else of what was sent is logged.
/// </summary>
public sealed class LoggingBehavior<TRequest, TResponse>(
    IUserContext userContext, TimeProvider timeProvider, ILogger<LoggingBehavior<TRequest, TResponse>> logger)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly IUserContext _userContext = userContext ?? throw new ArgumentNullException(nameof(userContext));
    private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    private readonly ILogger<LoggingBehavior<TRequest, TResponse>> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    public async Task<TResponse> Handle(
        TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        var name = typeof(TRequest).Name;
        // Queries are asked once a second while progress is watched.
        var level = request is IBaseQuery ? LogLevel.Debug : LogLevel.Information;
        var sentIds = MessageIds.Of(request);
        using var sent = _logger.BeginScope(sentIds);
        _logger.LogStarted(level, name, _userContext.Name, sentIds.Described());
        var started = _timeProvider.GetTimestamp();
        try
        {
            var response = await next(cancellationToken);
            var returnedIds = MessageIds.Of(response);
            using var returned = _logger.BeginScope(returnedIds);
            // The result's first, as they name what the request was about most exactly.
            var ids = returnedIds.Concat(sentIds).DistinctBy(id => id.Key).ToList().Described();
            if (response is not Ardalis.Result.IResult result)
            {
                _logger.LogFinished(level, name, ResultStatus.Ok, Elapsed(started), ids);
            }
            else if (result.IsSuccessful())
            {
                _logger.LogFinished(level, name, result.Status, Elapsed(started), ids);
            }
            else
            {
                var reason = result.RefusalMessage();
                _logger.LogRefused(
                    name, result.Status, Elapsed(started), ids, reason.Length > 0 ? reason : NoReason);
            }

            return response;
        }
        catch (Exception exception) when (exception.IsStoppingFor(cancellationToken))
        {
            _logger.LogCancelled(level, name, Elapsed(started), sentIds.Described());
            throw;
        }
        catch (Exception exception) when (exception.IsRefusal(out var outcome))
        {
            _logger.LogRefused(name, outcome, Elapsed(started), sentIds.Described(), exception.Message);
            throw;
        }
        catch (Exception exception)
        {
            _logger.LogCrashed(exception, name, Elapsed(started), sentIds.Described());
            throw;
        }
    }

    private const string NoReason = "No reason was given.";

    private long Elapsed(long started) => (long)_timeProvider.GetElapsedTime(started).TotalMilliseconds;
}
