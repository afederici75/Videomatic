using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Videomatic.SharedKernel.Behaviors.Tracing;
using Videomatic.SharedKernel.Behaviors.UnitOfWork;

namespace Videomatic.SharedKernel.Events;

/// <summary>
/// Publishes the saved events as they come due: new ones as soon as they are committed, and one whose
/// attempt failed after a delay. An event is published at least once, and each attempt has a span in the
/// trace the event was saved in.
/// </summary>
internal sealed class BackgroundDomainEventPublisherService(
    IServiceScopeFactory scopes,
    TimeProvider timeProvider,
    TracingBehaviorOptions tracing,
    ILogger<BackgroundDomainEventPublisherService> logger)
    : BackgroundService
{
    private readonly IServiceScopeFactory _scopes = scopes ?? throw new ArgumentNullException(nameof(scopes));
    private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    private readonly TracingBehaviorOptions _tracing = tracing ?? throw new ArgumentNullException(nameof(tracing));
    private readonly ILogger<BackgroundDomainEventPublisherService> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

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
                _logger.LogPublishingInterrupted(exception);
                await WaitBeforeReadingAgainAsync(stoppingToken);
            }
            catch (Exception exception) when (exception.IsStoppingFor(stoppingToken))
            {
                return;
            }
        }
    }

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

    private const int MaxAttempts = 3;

    // Picked, not measured.
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

    // Ends only when the app stops: the queue waits for what is saved next.
    private async Task PublishDueAsync(CancellationToken cancellationToken)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var queue = scope.ServiceProvider.GetRequiredService<IDomainEventQueue>();
        await foreach (var message in queue.ReadAsync(cancellationToken))
        {
            await PublishAsync(message, cancellationToken);
        }
    }

    private async Task PublishAsync(OutboxMessage message, CancellationToken cancellationToken)
    {
        var started = _timeProvider.GetTimestamp();
        var attempt = message.AttemptCount + 1;
        // Around saving a failure too, so that it is in the trace.
        using var span = _tracing.Source.StartActivity(
            $"Publish {message.Type}", ActivityKind.Internal, message.TraceParent);
        try
        {
            await PublishInUnitOfWorkAsync(message, message.ToDomainEvent(), cancellationToken);
        }
        catch (Exception exception) when (!exception.IsStoppingFor(cancellationToken))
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
                .SaveAsync(message, cancellationToken);
        }
    }

    // What the handlers save and the mark that the event is published are kept together, or not at all.
    private async Task PublishInUnitOfWorkAsync(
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

    private long Elapsed(long started) => (long)_timeProvider.GetElapsedTime(started).TotalMilliseconds;
}
