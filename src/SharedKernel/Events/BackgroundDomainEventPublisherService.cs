using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Videomatic.SharedKernel.Behaviors;
using Videomatic.SharedKernel.Behaviors.Tracing;
using Videomatic.SharedKernel.Behaviors.UnitOfWork;

namespace Videomatic.SharedKernel.Events;

/// <summary>
/// Publishes the saved events: new ones as soon as they are committed, and at every check those left
/// waiting or whose last attempt failed. An event is published at least once, and each attempt has a span
/// in the trace the event was saved in.
/// </summary>
internal sealed class BackgroundDomainEventPublisherService(
    IServiceScopeFactory scopes,
    DomainEventSignal signal,
    TimeProvider timeProvider,
    TracingBehaviorOptions tracing,
    ILogger<BackgroundDomainEventPublisherService> logger)
    : BackgroundService
{
    private readonly IServiceScopeFactory _scopes = scopes ?? throw new ArgumentNullException(nameof(scopes));
    private readonly DomainEventSignal _signal = signal ?? throw new ArgumentNullException(nameof(signal));
    private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    private readonly TracingBehaviorOptions _tracing = tracing ?? throw new ArgumentNullException(nameof(tracing));
    private readonly ILogger<BackgroundDomainEventPublisherService> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // The first check is at once, for what was left waiting.
        var nextCheck = _timeProvider.GetUtcNow();
        while (!stoppingToken.IsCancellationRequested)
        {
            // Only a check tries a failed event again, so that new events cannot use up its attempts.
            var checking = _timeProvider.GetUtcNow() >= nextCheck;
            if (checking)
            {
                nextCheck = _timeProvider.GetUtcNow() + CheckInterval;
            }

            try
            {
                await PublishWaitingAsync(checking, stoppingToken);
            }
            catch (Exception exception) when (!exception.IsStoppingFor(stoppingToken))
            {
                _logger.LogPublishingInterrupted(exception);
            }

            var untilNextCheck = nextCheck - _timeProvider.GetUtcNow();
            await _signal.WaitAsync(
                untilNextCheck > TimeSpan.Zero ? untilNextCheck : TimeSpan.Zero, stoppingToken);
        }
    }

    private const int MaxAttempts = 3;

    // Picked, not measured.
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(5);

    private async Task PublishWaitingAsync(bool includeFailed, CancellationToken cancellationToken)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var reader = scope.ServiceProvider.GetRequiredService<IDomainEventReader>();
        await foreach (var message in reader.ReadEventsAsync(includeFailed, cancellationToken))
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
        // None until the event has been read, which may be what fails.
        var ids = string.Empty;
        IDisposable? about = null;
        try
        {
            var domainEvent = message.ToDomainEvent();
            var carried = MessageIds.Of(domainEvent);
            span.SetTags(carried);
            ids = carried.Described();
            about = _logger.BeginScope(carried);
            _logger.LogPublishing(message.Type, message.Id, attempt, MaxAttempts, ids);
            await PublishInUnitOfWorkAsync(message, domainEvent, cancellationToken);
            _logger.LogPublished(message.Type, message.Id, Elapsed(started), ids);
        }
        catch (Exception exception) when (!exception.IsStoppingFor(cancellationToken))
        {
            span.MarkFailed(exception);
            message.Fail(exception, MaxAttempts);
            // Logged before it is saved, so that the reason is on record even if saving it fails too.
            if (message.Status == OutboxMessageStatus.Dead)
            {
                _logger.LogGivenUp(exception, message.Type, message.Id, attempt, Elapsed(started), ids);
            }
            else
            {
                _logger.LogToBeTriedAgain(
                    exception, message.Type, message.Id, attempt, MaxAttempts, Elapsed(started), ids);
            }

            // A new scope, as the failed attempt's may still hold what was undone.
            await using var scope = _scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IDomainEventReader>()
                .SaveAsync(message, cancellationToken);
        }
        finally
        {
            about?.Dispose();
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
        await scope.ServiceProvider.GetRequiredService<IDomainEventReader>()
            .SaveAsync(message, cancellationToken);
        transaction.Complete();
    }

    private long Elapsed(long started) => (long)_timeProvider.GetElapsedTime(started).TotalMilliseconds;
}
