using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Videomatic.SharedKernel.Behaviors.Tracing;
using Videomatic.SharedKernel.Behaviors.UnitOfWork;

namespace Videomatic.SharedKernel.Events;

/// <summary>
/// Publishes the saved events of one lane as they come due: new ones as soon as they are committed, and one
/// whose attempt failed after a delay. An event is published at least once, and each attempt has a span in the
/// trace the event was saved in. In a slow lane, a handler that takes long keeps its event and its work held,
/// and is cancelled once the work is no longer wanted.
/// </summary>
internal sealed class DomainEventLaneService(
    EventLane lane,
    EventLaneOptions options,
    IServiceScopeFactory scopes,
    TimeProvider timeProvider,
    TracingBehaviorOptions tracing,
    ILogger<DomainEventLaneService> logger)
    : BackgroundService
{
    private readonly EventLane _lane = lane ?? throw new ArgumentNullException(nameof(lane));
    private readonly EventLaneOptions _options = options ?? throw new ArgumentNullException(nameof(options));
    private readonly IServiceScopeFactory _scopes = scopes ?? throw new ArgumentNullException(nameof(scopes));
    private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    private readonly TracingBehaviorOptions _tracing = tracing ?? throw new ArgumentNullException(nameof(tracing));
    private readonly ILogger<DomainEventLaneService> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await PublishDueAsync(stoppingToken);
            }
            catch (Exception exception) when (!exception.IsStoppingFor(stoppingToken))
            {
                // Such as the database being away. What is saved is the record, so reading again loses nothing.
                _logger.LogPublishingInterrupted(exception, _lane.Name);
                await WaitBeforeReadingAgainAsync(stoppingToken);
            }
            catch (Exception exception) when (exception.IsStoppingFor(stoppingToken))
            {
                return;
            }
        }
    }

    private const int MaxAttempts = 3;

    // Picked, not measured.
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    private async Task WaitBeforeReadingAgainAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(RetryDelay, _timeProvider, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Stopping: the loop ends.
        }
    }

    // Ends only when the app stops: the queue waits for what is saved next.
    private async Task PublishDueAsync(CancellationToken cancellationToken)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var queue = scope.ServiceProvider.GetRequiredService<IDomainEventQueue>();
        await foreach (var message in queue.ReadAsync(_lane, cancellationToken))
        {
            await PublishAsync(message, cancellationToken);
        }
    }

    private async Task PublishAsync(OutboxMessage message, CancellationToken stopping)
    {
        var started = _timeProvider.GetTimestamp();
        var attempt = message.AttemptCount + 1;
        // Around saving a failure too, so that it is in the trace.
        using var span = _tracing.Source.StartActivity(
            $"Publish {message.Type}", ActivityKind.Internal, message.TraceParent);
        // Cancelled when the app stops, and also when the work is no longer wanted.
        using var handling = CancellationTokenSource.CreateLinkedTokenSource(stopping);
        try
        {
            var domainEvent = message.ToDomainEvent();
            using var renewing = new CancellationTokenSource();
            var renewal = _lane.IsSlow ? RenewWhileHandlingAsync(message, domainEvent, handling, renewing.Token) : Task.CompletedTask;
            try
            {
                await HandleAsync(message, domainEvent, handling.Token);
            }
            finally
            {
                await renewing.CancelAsync();
                await renewal;
            }
        }
        catch (OperationCanceledException) when (handling.IsCancellationRequested && !stopping.IsCancellationRequested)
        {
            // The work is gone, such as a Video that was Deleted. The handler has cleaned up after itself, and
            // there is nothing to try again.
            _logger.LogNoLongerWanted(message.Type, message.Id, _lane.Name);
            await SaveSucceededAsync(message, stopping);
        }
        catch (Exception exception) when (exception.IsStoppingFor(stopping) && _lane.IsSlow)
        {
            // Shutting down. The work is handed back and the event let go, so that the next start runs it at
            // once and no attempt is lost.
            await ReleaseAsync(message);
            throw;
        }
        catch (Exception exception) when (!exception.IsStoppingFor(stopping))
        {
            span.MarkFailed(exception);
            message.Fail(exception, MaxAttempts, _timeProvider.GetUtcNow() + RetryDelay);
            // Logged before it is saved, so that the reason is on record even if saving it fails too.
            if (message.Status == OutboxMessageStatus.Dead)
            {
                _logger.LogGivenUp(exception, message.Type, message.Id, attempt, Elapsed(started));
            }
            else
            {
                _logger.LogToBeTriedAgain(
                    exception, message.Type, message.Id, attempt, MaxAttempts, Elapsed(started));
            }

            // A new scope, as the failed attempt's may still hold what was undone.
            await using var scope = _scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IDomainEventQueue>()
                .SaveAsync(message, stopping);
        }
    }

    private Task HandleAsync(OutboxMessage message, IDomainEvent domainEvent, CancellationToken cancellationToken) =>
        _lane.IsSlow
            ? HandleEachSaveAtOnceAsync(message, domainEvent, cancellationToken)
            : HandleInOneTransactionAsync(message, domainEvent, cancellationToken);

    // What the handlers save and the mark that the event is published are kept together, or not at all.
    private async Task HandleInOneTransactionAsync(
        OutboxMessage message, IDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        await using var scope = _scopes.CreateAsyncScope();
        using var transaction = UnitOfWorkTransaction.Begin();
        await scope.ServiceProvider.GetRequiredService<IDomainEventPublisher>()
            .PublishAsync(domainEvent, cancellationToken);
        message.Succeed(_timeProvider);
        await scope.ServiceProvider.GetRequiredService<IDomainEventQueue>()
            .SaveAsync(message, cancellationToken);
        transaction.Complete();
    }

    // The handler keeps what it changes as it goes, such as the claim on a Job before the work starts. A
    // handler that is run again must therefore find its work in whatever state it was left.
    private async Task HandleEachSaveAtOnceAsync(
        OutboxMessage message, IDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        await using (var scope = _scopes.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IDomainEventPublisher>()
                .PublishAsync(domainEvent, cancellationToken);
        }

        await SaveHandledAsync(message, domainEvent, cancellationToken);
    }

    // Done, or to be done again at the time the work gives, such as when a failed attempt's Job starts anew.
    private async Task SaveHandledAsync(
        OutboxMessage message, IDomainEvent domainEvent, CancellationToken cancellationToken)
    {
        DateTimeOffset? next;
        await using (var scope = _scopes.CreateAsyncScope())
        {
            var starts = new List<DateTimeOffset>();
            foreach (var lease in scope.ServiceProvider.GetServices<IHandlingLease>())
            {
                if (await lease.NextStartAsync(domainEvent, cancellationToken) is { } start)
                {
                    starts.Add(start);
                }
            }

            next = starts.Count == 0 ? null : starts.Min();
        }

        if (next is { } dueOn)
        {
            message.HandAgain(dueOn);
            await using var scope = _scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IDomainEventQueue>()
                .SaveAsync(message, cancellationToken);
            return;
        }

        await SaveSucceededAsync(message, cancellationToken);
    }

    // Not cancellable, as the app is stopping and this is what it must still do. A try that fails leaves the
    // hold and the lease to run out, which a crash does as well.
    private async Task ReleaseAsync(OutboxMessage message)
    {
        try
        {
            using var limit = new CancellationTokenSource(ReleaseWithin, _timeProvider);
            var domainEvent = message.ToDomainEvent();
            await using (var scope = _scopes.CreateAsyncScope())
            {
                foreach (var lease in scope.ServiceProvider.GetServices<IHandlingLease>())
                {
                    await lease.ReleaseAsync(domainEvent, limit.Token);
                }
            }

            message.Release();
            await using var saving = _scopes.CreateAsyncScope();
            await saving.ServiceProvider.GetRequiredService<IDomainEventQueue>().SaveAsync(message, limit.Token);
        }
        catch (Exception exception)
        {
            _logger.LogReleaseFailed(exception, message.Type, message.Id);
        }
    }

    private static readonly TimeSpan ReleaseWithin = TimeSpan.FromSeconds(5);

    private async Task SaveSucceededAsync(OutboxMessage message, CancellationToken cancellationToken)
    {
        message.Succeed(_timeProvider);
        await using var scope = _scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IDomainEventQueue>()
            .SaveAsync(message, cancellationToken);
    }

    // At each interval holds the event and its work for longer, until told to stop. If the work is no longer
    // wanted, cancels the handler. A renewal that fails is tried again at the next interval.
    private async Task RenewWhileHandlingAsync(
        OutboxMessage message, IDomainEvent domainEvent, CancellationTokenSource handling, CancellationToken done)
    {
        using var timer = new PeriodicTimer(_options.RenewalInterval, _timeProvider);
        try
        {
            while (await timer.WaitForNextTickAsync(done))
            {
                try
                {
                    await using var scope = _scopes.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<IDomainEventQueue>().RenewAsync(message, done);
                    foreach (var lease in scope.ServiceProvider.GetServices<IHandlingLease>())
                    {
                        if (!await lease.RenewAsync(domainEvent, done))
                        {
                            // Not once the handler has finished, as its work is then done, not unwanted.
                            if (!done.IsCancellationRequested)
                            {
                                await handling.CancelAsync();
                            }

                            return;
                        }
                    }
                }
                catch (Exception exception) when (!exception.IsStoppingFor(done))
                {
                    _logger.LogRenewalFailed(exception, message.Type, message.Id);
                }
            }
        }
        catch (OperationCanceledException) when (done.IsCancellationRequested)
        {
            // The handler has finished.
        }
    }

    private long Elapsed(long started) => (long)_timeProvider.GetElapsedTime(started).TotalMilliseconds;
}
