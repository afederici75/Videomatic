using System.Diagnostics;
using System.Transactions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using Videomatic.Application;
using Videomatic.Infrastructure.Persistence;
using Videomatic.SharedKernel.UserContext;
using IsolationLevel = System.Transactions.IsolationLevel;

namespace Videomatic.Infrastructure.Outbox;

/// <summary>
/// Delivers the outbox's events, oldest first. What an event's handlers change is saved together with
/// its delivery, and one that cannot be delivered yet holds no other back.
/// </summary>
internal sealed partial class OutboxDelivery(
    IServiceScopeFactory scopes,
    OutboxSignal signal,
    WorkerOptions options,
    TimeProvider timeProvider,
    ILogger<OutboxDelivery> logger) : BackgroundService
{
    private const string UserName = "outbox";
    private const string SpanPrefix = "Deliver ";

    private readonly IServiceScopeFactory _scopes = scopes ?? throw new ArgumentNullException(nameof(scopes));
    private readonly OutboxSignal _signal = signal ?? throw new ArgumentNullException(nameof(signal));
    private readonly WorkerOptions _options = options ?? throw new ArgumentNullException(nameof(options));
    private readonly TimeProvider _timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));
    private readonly ILogger<OutboxDelivery> _logger = logger ?? throw new ArgumentNullException(nameof(logger));

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var cleanAt = DateTimeOffset.MinValue;
        while (!stoppingToken.IsCancellationRequested)
        {
            // An exception escaping here would stop the whole app.
            try
            {
                foreach (var id in await Waiting(stoppingToken))
                {
                    await TryDeliver(id, stoppingToken);
                }

                if (_timeProvider.GetUtcNow() >= cleanAt)
                {
                    await RemoveOld(stoppingToken);
                    cleanAt = _timeProvider.GetUtcNow() + _options.CleanupInterval;
                }

                await _signal.Wait(_options.EventCheck, stoppingToken);
            }
            catch (Exception exception) when (exception.IsStoppingFor(stoppingToken))
            {
                return;
            }
            catch (Exception exception)
            {
                LogCheckFailed(_logger, exception);
                await Task.Delay(_options.EventCheck, _timeProvider, stoppingToken);
            }
        }
    }

    private async Task<IReadOnlyList<OutboxMessageId>> Waiting(CancellationToken cancellationToken)
    {
        using var quiet = SuppressInstrumentationScope.Begin();
        await using var scope = _scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<VideomaticDbContext>().OutboxMessages
            .Where(message => message.DeliveredOn == null)
            .OrderBy(message => message.Id)
            .Select(message => message.Id)
            .ToListAsync(cancellationToken);
    }

    private async Task TryDeliver(OutboxMessageId id, CancellationToken cancellationToken)
    {
        try
        {
            await Deliver(id, cancellationToken);
        }
        catch (Exception exception) when (!exception.IsStoppingFor(cancellationToken))
        {
            // What went wrong in a handler is logged around it already.
            LogNotDelivered(_logger, id.Value);
            if (exception is not EventPostponedException)
            {
                LogDeliveryFailed(_logger, exception, id.Value);
            }
        }
    }

    private async Task Deliver(OutboxMessageId id, CancellationToken cancellationToken)
    {
        await using var scope = _scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<BackgroundUser>().ActAs(UserName);
        var database = scope.ServiceProvider.GetRequiredService<VideomaticDbContext>();
        string type;
        string? traceParent;
        using (SuppressInstrumentationScope.Begin())
        {
            var header = await database.OutboxMessages
                .Where(message => message.Id == id)
                .Select(message => new { message.Type, message.TraceParent })
                .SingleAsync(cancellationToken);
            (type, traceParent) = (header.Type, header.TraceParent);
        }

        Activity.Current = null;
        ActivityContext.TryParse(traceParent, null, out var parent);
        using var span = ApplicationTelemetry.Traces.StartActivity(SpanPrefix + type, ActivityKind.Consumer, parent);
        using var transaction = new TransactionScope(
            TransactionScopeOption.Required,
            new TransactionOptions { IsolationLevel = IsolationLevel.ReadCommitted },
            TransactionScopeAsyncFlowOption.Enabled);
        var row = await database.OutboxMessages.SingleAsync(message => message.Id == id, cancellationToken);
        await scope.ServiceProvider.GetRequiredService<IEventPublisher>().Publish(row.Read(), cancellationToken);
        row.Deliver(_timeProvider.GetUtcNow().UtcDateTime);
        await database.SaveChangesAsync(cancellationToken);
        transaction.Complete();
    }

    private async Task RemoveOld(CancellationToken cancellationToken)
    {
        using var quiet = SuppressInstrumentationScope.Begin();
        await using var scope = _scopes.CreateAsyncScope();
        var before = _timeProvider.GetUtcNow().UtcDateTime - _options.DeliveredEventLife;
        await scope.ServiceProvider.GetRequiredService<VideomaticDbContext>().OutboxMessages
            .Where(message => message.DeliveredOn < before)
            .ExecuteDeleteAsync(cancellationToken);
    }

    [LoggerMessage(LogLevel.Error, "Events could not be looked for; trying again")]
    private static partial void LogCheckFailed(ILogger logger, Exception exception);

    [LoggerMessage(LogLevel.Debug, "Event {OutboxMessageId} will be delivered again")]
    private static partial void LogNotDelivered(ILogger logger, int outboxMessageId);

    [LoggerMessage(LogLevel.Warning, "Event {OutboxMessageId} was not delivered")]
    private static partial void LogDeliveryFailed(ILogger logger, Exception exception, int outboxMessageId);
}
